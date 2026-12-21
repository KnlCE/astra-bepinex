// SPDX-License-Identifier: MIT
using System;
using Astra.Bridge;
using UnityEngine;
using UnityEngine.Rendering;

namespace Astra.Unity
{
    /// <summary>
    /// What a Built-in game's image effects do to its own picture, for her when she is drawn AFTER them
    /// (a game that reads its camera's depth texture for its own effects: MiSide's outlines). The game's
    /// colour grading, exposure and tonemapper never reach her picture there: in MiSide she stood darker
    /// and less warm than the room around her. So the game's picture is measured. A small copy of it is
    /// taken right BEFORE its image effects (first at BeforeImageEffects, where a post-processing stack
    /// runs its own buffer) and one when the camera is done (AfterEverything). Per channel, the median of
    /// after / before over the world's mid-tones, her own box left out, is what the effects did to the
    /// world. That gain, taken to linear light and smoothed over about a second, is folded into every
    /// light value sent to her engine (<see cref="LightFeed.Grade"/>), so she comes out of her engine as
    /// the game's effects would have made her. Nothing here reads a game's settings: any stack, any
    /// effect, by its result. The reading itself is <see cref="EffectsLaw"/>'s.
    /// <para>
    /// Read back every half second where the GPU can do it without waiting (Mono), else every 2 s with a
    /// read that waits for the GPU (a stripped IL2CPP build keeps no asynchronous one): the copies are
    /// 64×36.
    /// </para>
    /// </summary>
    public sealed class PictureGrade
    {
        public const int W = 64, H = 36;

        readonly CommandBuffer beforeCmd = new CommandBuffer { name = "Astra grade before" };
        readonly CommandBuffer afterCmd = new CommandBuffer { name = "Astra grade after" };
        RenderTexture before, after;
        Texture2D read;
        Camera attached;
        int seenBuffers = -1, nextOrderCheck;
        float nextRead, lastRead = -1f;
        bool firstSaid, orderSaid, unrelatedSaid, gotOne;
        readonly double[] logGain = new double[3]; // smoothed log of Gain, per channel
        readonly float[] b = new float[W * H * 3], a = new float[W * H * 3];
        Func<int, int, bool> isHers;
        string line, lastLine;
        float nextLine;
        double stallMs;
#if !IL2CPP
        int pair, gotParts;
        float sentAt;
#endif

        /// <summary>Her box in the camera's viewport (0..1, y up), left out of both copies; null = none.</summary>
        public Rect? Her { get; set; }

        /// <summary>What the game's image effects do to light, per channel, as a multiplier for every light
        /// value she is sent (1, 1, 1 while nothing is measured, or when she is drawn before them).</summary>
        public Vector3 Gain { get; private set; } = Vector3.one;

        /// <summary>One line for the log, when the gain changed: at most every 10 s, else null.</summary>
        public string TakeLine()
        {
            if (line == null || line == lastLine || Time.unscaledTime < nextLine) return null;
            lastLine = line;
            nextLine = Time.unscaledTime + 10f;
            return line;
        }

        /// <summary>Lines said once (how it reads, a buffer it could not put first).</summary>
        public Action<string> Note { get; set; }

        /// <summary>Measure <paramref name="cam"/> from now on (called every frame she is drawn after its
        /// image effects).</summary>
        public void Attach(Camera cam)
        {
            if (attached != cam) Detach();
            if (before == null || !before.IsCreated() || after == null || !after.IsCreated())
            {
                Release();
                before = Small("Astra grade before");
                after = Small("Astra grade after");
                beforeCmd.Clear();
                // The picture the camera rendered, as its post-processing reads it (CameraTarget), then
                // that target bound again for whatever runs next at this event.
                beforeCmd.Blit(BuiltinRenderTextureType.CameraTarget, before);
                beforeCmd.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
                afterCmd.Clear();
                // What the camera finally drew into (its own buffers in a game that sets them): the last
                // thing of this camera, so nothing of it draws after this into the copy.
                afterCmd.Blit(BuiltinRenderTextureType.CurrentActive, after);
                seenBuffers = -1;
            }
            if (attached != cam)
            {
                cam.AddCommandBuffer(CameraEvent.BeforeImageEffects, beforeCmd);
                cam.AddCommandBuffer(CameraEvent.AfterEverything, afterCmd);
                attached = cam;
                seenBuffers = -1;
                nextRead = Time.unscaledTime + 0.5f;
            }
            // First at its event, before the game's own post-processing buffer there; checked again when
            // the camera's buffers change, and once a second anyway (a buffer swapped for another).
            if (cam.commandBufferCount != seenBuffers || Time.frameCount >= nextOrderCheck)
            {
                bool first = Compat.KeepFirst(cam, CameraEvent.BeforeImageEffects, beforeCmd, out _, out string why);
                if (!first && !orderSaid)
                {
                    orderSaid = true;
                    Note?.Invoke($"her colour through the game's image effects: cannot put the copy before them ({why}); a game with a post-processing buffer there reads as unchanged");
                }
                seenBuffers = cam.commandBufferCount;
                nextOrderCheck = Time.frameCount + 60;
            }
        }

        /// <summary>Stop measuring: the buffers off the camera, her light ungraded.</summary>
        public void Detach()
        {
            if (attached != null)
            {
                attached.RemoveCommandBuffer(CameraEvent.BeforeImageEffects, beforeCmd);
                attached.RemoveCommandBuffer(CameraEvent.AfterEverything, afterCmd);
            }
            attached = null;
            Gain = Vector3.one;
            logGain[0] = logGain[1] = logGain[2] = 0;
            gotOne = false;
#if !IL2CPP
            pair++;
#endif
        }

        static RenderTexture Small(string name)
        {
            var rt = new RenderTexture(W, H, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
            };
            rt.Create();
            return rt;
        }

        void Release()
        {
            if (before != null) UnityEngine.Object.Destroy(before);
            if (after != null) UnityEngine.Object.Destroy(after);
            before = after = null;
        }

        /// <summary>Read the copies back when due (call once a frame).</summary>
        public void Tick()
        {
            if (attached == null || before == null || Time.unscaledTime < nextRead) return;
#if !IL2CPP
            if (SystemInfo.supportsAsyncGPUReadback)
            {
                if (gotParts < 0 && Time.unscaledTime - sentAt < 3f) return; // a pair still out
                nextRead = Time.unscaledTime + 0.5f;
                int p = ++pair;
                gotParts = -1;
                sentAt = Time.unscaledTime;
                SayFirst("read back without waiting, every 0.5 s");
                AsyncGPUReadback.Request(before, 0, TextureFormat.RGBAFloat, r => Took(r, p, b));
                AsyncGPUReadback.Request(after, 0, TextureFormat.RGBAFloat, r => Took(r, p, a));
                return;
            }
#endif
            nextRead = Time.unscaledTime + 2f;
            SayFirst("read back every 2 s, waiting for the GPU (this build has no read that does not)");
            if (read == null) read = new Texture2D(W, H * 2, TextureFormat.RGBAHalf, false, true) { hideFlags = HideFlags.HideAndDontSave };
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var was = RenderTexture.active;
            try
            {
                RenderTexture.active = before;
                read.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                RenderTexture.active = after;
                read.ReadPixels(new Rect(0, 0, W, H), 0, H);
            }
            finally
            {
                RenderTexture.active = was;
            }
            var px = read.GetPixels();
            stallMs = watch.Elapsed.TotalMilliseconds;
            for (int i = 0; i < W * H; i++)
            {
                Color cb = px[i], ca = px[W * H + i];
                b[i * 3] = cb.r; b[i * 3 + 1] = cb.g; b[i * 3 + 2] = cb.b;
                a[i * 3] = ca.r; a[i * 3 + 1] = ca.g; a[i * 3 + 2] = ca.b;
            }
            Measure();
        }

        void SayFirst(string how)
        {
            if (firstSaid) return;
            firstSaid = true;
            Note?.Invoke($"her colour through the game's image effects (she is drawn after them): the game's picture measured before and after them, {how}");
        }

#if !IL2CPP
        void Took(AsyncGPUReadbackRequest r, int p, float[] into)
        {
            if (p != pair) return;
            if (r.hasError || !r.done)
            {
                gotParts = 0;
                return;
            }
            var data = r.GetData<float>();
            int n = Mathf.Min(data.Length / 4, W * H);
            for (int i = 0; i < n; i++)
            {
                into[i * 3] = data[i * 4];
                into[i * 3 + 1] = data[i * 4 + 1];
                into[i * 3 + 2] = data[i * 4 + 2];
            }
            gotParts = gotParts < 0 ? 1 : gotParts + 1;
            if (gotParts < 2) return;
            gotParts = 0;
            stallMs = 0;
            Measure();
        }
#endif

        /// <summary>Whether pixel (x, y) of a copy is in her box, either way up.</summary>
        bool IsHers(int x, int y)
        {
            if (!(Her is Rect r)) return false;
            float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
            return u >= r.xMin && u <= r.xMax && ((v >= r.yMin && v <= r.yMax) || (1f - v >= r.yMin && 1f - v <= r.yMax));
        }

        void Measure()
        {
            var got = EffectsLaw.Measure(b, a, W, H, Her.HasValue ? (isHers ??= IsHers) : null);
            if (!got.Ok)
            {
                if (got.Apart > EffectsLaw.Unrelated && !unrelatedSaid)
                {
                    unrelatedSaid = true;
                    Note?.Invoke($"her colour through the game's image effects: {got.Why}: left as it is");
                }
                return;
            }
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            // About a second to settle; the first reading at once.
            float now = Time.unscaledTime;
            double k = !gotOne ? 1 : 1 - Math.Exp(-(now - lastRead) / 1.0);
            lastRead = now;
            gotOne = true;
            Settle(0, got.R, linear, k);
            Settle(1, got.G, linear, k);
            Settle(2, got.B, linear, k);
            Gain = new Vector3((float)Math.Exp(logGain[0]), (float)Math.Exp(logGain[1]), (float)Math.Exp(logGain[2]));
            line = $"the game's image effects change its picture ×{got.R:0.00}/{got.G:0.00}/{got.B:0.00} over its mid-tones "
                   + $"({got.Pixels} px{(got.Flipped ? ", one copy upside down" : "")}{(stallMs > 0 ? $", read in {stallMs:0.#} ms" : "")}): her light ×{Gain.x:0.00}/{Gain.y:0.00}/{Gain.z:0.00}";
        }

        void Settle(int c, double measured, bool linear, double k)
        {
            logGain[c] += (Math.Log(EffectsLaw.LightGain(measured, linear)) - logGain[c]) * k;
        }

        /// <summary>Her box in the camera's viewport, a little larger than her: from her feet and her
        /// height. Null when she is behind the camera.</summary>
        public static Rect? AreaOf(Camera cam, Vector3 feet, float height)
        {
            var up = Vector3.up * height;
            var side = cam.transform.right * (height * 0.3f);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (var p in new[] { feet - side, feet + side, feet + up - side, feet + up + side })
            {
                var v = cam.WorldToViewportPoint(p);
                if (v.z <= 0f) return null;
                min = Vector2.Min(min, v);
                max = Vector2.Max(max, v);
            }
            var size = max - min;
            min -= size * 0.15f;
            max += size * 0.15f;
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
