// SPDX-License-Identifier: MIT
using System;
using System.Runtime.CompilerServices;
using Astra.Bridge;
using UnityEngine;

namespace Astra.Unity
{
    /// <summary>
    /// She in a 2D game: a flat picture among the game's own sprites, on the player's sorting layer, just behind
    /// them. The game itself then puts its foreground and its interface over her, moves its camera and runs its
    /// effects, whatever its pipeline; nothing is composited and no depth is read.
    /// <para>
    /// The engine draws her for a camera of our own (<see cref="Lens"/>), far off and narrow, that always looks at
    /// the middle of her: her place in its picture never changes, so a picture a frame old is shown where she is
    /// NOW and she never trails. A 3D character stands in it as well as a 2D one.
    /// </para>
    /// </summary>
    sealed class WorldCard : IDisposable
    {
        /// <summary>What the lens holds, in her heights: room for a jump's arms and a long tail of hair.</summary>
        const float Holds = 1.7f;
        /// <summary>The lens's field of view, degrees: nearly flat, as the game around her is.</summary>
        internal const float Fov = 12f;
        /// <summary>Its picture's sizes, pixels: a new one makes new textures, so it goes in steps.</summary>
        const int Least = 128, Step = 64;
        /// <summary>Behind the player by this, in her heights.</summary>
        const float Behind = 0.02f;

        GameObject host;
        Mesh mesh;
        MeshRenderer renderer;
        Material material;
        Texture2D texture;
        byte[] straight = new byte[0];
        long seen;
        int pixels;
        Renderer beside;
        float nextLook;
        bool have, stands;
        Vector3 lastFeet;
        FlatLook.Drawn drawn;

        /// <summary>How tall her character is drawn, as a share of the height she is given; 0 until a picture came.</summary>
        internal float Tall => drawn.Tall;

        internal Action<string> Note;

        /// <summary>The camera the engine draws her for, this frame.</summary>
        internal struct Lens
        {
            public Vector3 Eye, Right, Up, Forward;
            /// <summary>The side of the square it holds at her, units, and of its picture, pixels.</summary>
            public float Span;
            public int Pixels;
        }

        /// <summary>The lens for her at <paramref name="feet"/>, <paramref name="height"/> tall, as sharp as
        /// <paramref name="cam"/> shows her.</summary>
        internal Lens LensOn(Camera cam, Vector3 feet, float height, int most)
        {
            var pose = CameraPose.Of(cam);
            // Upright, whatever the game's camera does: it is the card that is seen through that camera.
            var forward = FollowBrain.Horizontal(pose.Fwd);
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            float span = height * Holds;
            var middle = feet + Vector3.up * (height * 0.5f);
            // Units of the world the game's picture is high, where she stands.
            float m11 = Mathf.Max(Mathf.Abs(cam.projectionMatrix.m11), 1e-4f);
            float high = 2f / m11 * (cam.orthographic ? 1f : Mathf.Max(Vector3.Dot(middle - pose.Pos, pose.Fwd), 1e-3f));
            float wanted = cam.pixelHeight * span / high;
            if (pixels == 0 || wanted > pixels || wanted < pixels - 1.5f * Step)
                pixels = Mathf.Clamp(Mathf.CeilToInt(wanted / Step) * Step, Least, Mathf.Max(Least, most));
            return new Lens
            {
                Eye = middle - forward * (span * 0.5f / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad)),
                Right = Vector3.Cross(Vector3.up, forward),
                Up = Vector3.up,
                Forward = forward,
                Span = span,
                Pixels = pixels,
            };
        }

        /// <summary>Before the game's camera renders: the newest picture of her, where she is now.</summary>
        public void Update(FrameRing ring, CameraFeed shots, Camera cam, GameObject player, Vector3 feet, float height, bool show)
        {
            if (ring == null)
            {
                Hide();
                return;
            }
            Ensure();
            stands = (feet - lastFeet).sqrMagnitude < 1e-8f;
            lastFeet = feet;
            Take(ring, shots);
            if (!have || !show)
            {
                Hide();
                return;
            }
            Sort(player, cam);
            var forward = FollowBrain.Horizontal(cam.transform.forward);
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            float span = height * Holds;
            var t = host.transform;
            t.position = feet + Vector3.up * (height * 0.5f) + forward * (height * Behind);
            t.rotation = Quaternion.LookRotation(forward, Vector3.up);
            t.localScale = new Vector3(span, span, 1);
            renderer.enabled = true;
        }

        void Take(FrameRing ring, CameraFeed shots)
        {
            if (!ring.TryLatestOf(0, ref seen, out var f)) return;
            // Drawn for the game's own camera (she has only just become flat): not a picture for a card.
            if (!shots.Find(f.HostFrame, out var shot) || !shot.Card) return;
            int x = f.Cropped ? f.CropX : 0, y = f.Cropped ? f.CropY : 0;
            int w = f.Cropped ? f.CropW : f.Width, h = f.Cropped ? f.CropH : f.Height;
            if (f.Width < 1 || f.Height < 1 || w < 1 || h < 1)
            {
                have = false;
                return;
            }
            int bytes = w * h * 4;
            if (straight.Length < bytes) straight = new byte[bytes + bytes / 4];
            unsafe
            {
                fixed (byte* to = straight)
                {
                    CardPixels.Straight((byte*)f.Colour, to, w, h);
                    int first = CardPixels.Top((byte*)f.Colour, w, h);
                    if (!ring.StillValid(ref f)) return; // torn: the last whole picture stays
                    // Her feet are half her height under the lens's middle (LensOn).
                    if (first < h) drawn.See((0.5f - (float)(y + first) / f.Height) * Holds + 0.5f, stands, Time.unscaledTime);
                    if (texture == null || texture.width != w || texture.height != h)
                    {
                        if (texture != null) UnityEngine.Object.Destroy(texture);
                        // Display-encoded colour: the game's colour space decodes it, as it does its own art.
                        texture = new Texture2D(w, h, TextureFormat.RGBA32, false, false)
                        {
                            name = "Astra card", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
                        };
                        material.mainTexture = texture;
                    }
                    texture.LoadRawTextureData((IntPtr)to, bytes);
                    texture.Apply(false, false);
                }
            }
            // Her rectangle's place in the square the lens holds, −½..½, y up.
            float left = (float)x / f.Width - 0.5f, top = 0.5f - (float)y / f.Height;
            Corners(left, top - (float)h / f.Height, left + (float)w / f.Width, top);
            have = true;
        }

        readonly Vector3[] corners = new Vector3[4];

        void Corners(float l, float b, float r, float t)
        {
            corners[0] = new Vector3(l, b, 0);
            corners[1] = new Vector3(l, t, 0);
            corners[2] = new Vector3(r, t, 0);
            corners[3] = new Vector3(r, b, 0);
            mesh.vertices = corners;
            // Her whole square, not the rectangle of the moment: sprites are sorted by their middles.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(1, 1, 0.01f));
        }

        /// <summary>The player's layer, sorting layer and order, looked at again now and then: a game may move them
        /// between layers.</summary>
        void Sort(GameObject player, Camera cam)
        {
            if (beside != null && Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 1f;
            var found = Body(player);
            if (found == null)
            {
                if (beside == null) host.layer = ShadowCaster.LayerSeenBy(cam);
                return;
            }
            renderer.sortingLayerID = found.sortingLayerID;
            renderer.sortingOrder = found.sortingOrder;
            if (found.sharedMaterial != null) material.renderQueue = found.sharedMaterial.renderQueue;
            host.layer = found.gameObject.layer;
            if (found != beside)
                Note?.Invoke($"drawn as a sprite beside '{found.name}': sorting layer '{found.sortingLayerName}', order {found.sortingOrder}, queue {material.renderQueue}");
            beside = found;
        }

        /// <summary>What draws the player themselves: their own object's picture, else the largest of its parts
        /// (<see cref="FlatLook"/>).</summary>
        internal static Renderer Body(GameObject player)
        {
            if (player == null) return null;
            var own = Compat.Get<Renderer>(player);
            if (own != null && own.enabled && own.bounds.size.y > 0) return own;
            var look = Compat.Exists<Collider2D>() ? LookAt(player) : FlatLook.At(0, 0);
            Renderer found = null;
            foreach (var r in player.GetComponentsInChildren<Renderer>())
            {
                if (r == null || !r.enabled) continue;
                var size = r.bounds.size;
                if (look.Better(size.x, size.y)) found = r;
            }
            return found;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static FlatLook LookAt(GameObject player)
        {
            var body = Compat.Get<Collider2D>(player);
            return body != null ? FlatLook.At(body.bounds.size.x, body.bounds.size.y) : FlatLook.At(0, 0);
        }

        void Ensure()
        {
            if (host != null) return;
            Dispose(); // the game destroyed it: what is left of it goes too, and nothing shows before the next picture
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) throw new NotSupportedException("this game has no 'Sprites/Default' shader");
            host = new GameObject("Astra") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(host);
            material = new Material(shader) { name = "Astra card", hideFlags = HideFlags.HideAndDontSave };
            mesh = new Mesh { name = "Astra card", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            Corners(-0.5f, -0.5f, 0.5f, 0.5f);
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            mesh.colors32 = new[] { White, White, White, White };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            host.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = host.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        static readonly Color32 White = new Color32(255, 255, 255, 255);

        void Hide()
        {
            if (renderer != null) renderer.enabled = false;
        }

        /// <summary>A new session of the engine: nothing it drew before counts.</summary>
        public void Reset(long floor = 0)
        {
            seen = floor;
            have = false;
            Hide();
        }

        public void Dispose()
        {
            if (host != null) UnityEngine.Object.Destroy(host);
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
            if (material != null) UnityEngine.Object.Destroy(material);
            if (texture != null) UnityEngine.Object.Destroy(texture);
            host = null;
            renderer = null;
            mesh = null;
            material = null;
            texture = null;
            beside = null; // a new card takes the player's layer and order at once
            have = false;
        }
    }
}
