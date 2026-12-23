// SPDX-License-Identifier: MIT
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
#if IL2CPP
using Il2CppInterop.Runtime.InteropTypes.Arrays;
#endif

namespace Astra.Unity
{
    /// <summary>A 2D game's player as the rest of the foundation knows them. It names no type of Unity's 2D
    /// physics: a method that so much as mentions <see cref="Body2D"/> loads that class, and its fields' types, as it
    /// compiles, which fails in a build without the module.</summary>
    abstract class FlatBody
    {
        /// <summary>Still a body to follow (not destroyed with its scene).</summary>
        public abstract bool Alive { get; }

        /// <summary>Their feet and height, from the shape they collide with; false while they have none (the game
        /// switched it off for a scene of its own).</summary>
        public abstract bool Read(out Vector3 feet, out float height);

        /// <summary>They stand on something their layer collides with; or the game is seen from above. After a
        /// <see cref="Read"/> that answered true.</summary>
        public abstract bool Grounded(float dt);
    }

    /// <summary>
    /// A player of a 2D game: the body Unity's 2D physics knows them by. Every use of that module is in this
    /// file, behind methods of their own: a build without it (most 3D games) fails only here, at the caller's
    /// <c>Feature</c>. Mentioned only by methods that run inside one (<see cref="FlatBody"/>).
    /// </summary>
    sealed class Body2D : FlatBody
    {
        GameObject root;
        Rigidbody2D body;
        /// <summary>The shapes on the player's own object, or the child's that stands for them.</summary>
        Collider2D[] shapes;
        /// <summary>Their whole outline and the layer it collides on, as last read.</summary>
        Bounds whole;
        int layer;
        float lookAgain, weightless;
        readonly Hits hits = new Hits();

        /// <summary>The ray's answers, an il2cpp array under IL2CPP (a managed one would be copied and lost). Room for
        /// the player's own shapes too, which the ray begins in.</summary>
        sealed class Hits
        {
#if IL2CPP
            public readonly Il2CppStructArray<RaycastHit2D> All = new Il2CppStructArray<RaycastHit2D>(16);
#else
            public readonly RaycastHit2D[] All = new RaycastHit2D[16];
#endif
        }

        /// <summary>No gravity on them for this long is a view from above: they are always on the ground, s. A dash
        /// lifts gravity for a moment too.</summary>
        const float Above = 3f;
        /// <summary>Their shapes are looked up anew this often, and this soon while there is none to use, s.</summary>
        const float Every = 1f, Soon = 0.1f;

        /// <summary><paramref name="go"/>'s 2D body, or null: it has none, or a 3D one as well.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Body2D Of(GameObject go)
        {
            if (go == null || !Compat.Exists<Collider2D>()) return null;
            var found = new Body2D { root = go, body = Compat.Get<Rigidbody2D>(go) };
            found.Look();
            return found.Outline() ? found : null;
        }

        /// <summary><paramref name="go"/> itself is a body of 2D physics, its shape switched on or not.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool On(GameObject go) => go != null && Compat.Exists<Collider2D>()
            && (Compat.Get<Rigidbody2D>(go) != null || Compat.Get<Collider2D>(go) != null);

        /// <summary>A shape that says where they are: switched off, on an inactive object or out of the physics it
        /// has empty bounds, at the world's origin.</summary>
        static bool Usable(Collider2D c) => c != null && c.isActiveAndEnabled && !c.isTrigger && c.bounds.size.y > 0;

        void Look()
        {
            var own = new List<Collider2D>();
            bool any = false;
            foreach (var c in root.GetComponents<Collider2D>())
            {
                own.Add(c);
                any |= Usable(c);
            }
            // The shape may be on a child (an animated body part); the rigidbody is what makes them a body.
            if (!any && body != null)
                foreach (var c in root.GetComponentsInChildren<Collider2D>())
                    if (Usable(c)) { own.Add(c); break; }
            shapes = own.ToArray();
        }

        /// <summary>All their shapes in use now as one: a body is often a box with a circle for its feet, and a
        /// crouch switches one of two off.</summary>
        bool Outline()
        {
            bool any = false;
            foreach (var c in shapes)
            {
                if (!Usable(c)) continue;
                if (any) whole.Encapsulate(c.bounds);
                else
                {
                    whole = c.bounds;
                    layer = c.gameObject.layer;
                }
                any = true;
            }
            return any;
        }

        public override bool Alive => root != null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public override bool Read(out Vector3 feet, out float height)
        {
            feet = default;
            height = 0;
            bool any = Outline();
            if (Time.unscaledTime >= lookAgain)
            {
                Look();
                any = Outline();
                lookAgain = Time.unscaledTime + (any ? Every : Soon);
            }
            if (!any)
            {
                lookAgain = Mathf.Min(lookAgain, Time.unscaledTime + Soon);
                return false;
            }
            feet = new Vector3(whole.center.x, whole.min.y, root.transform.position.z);
            height = whole.size.y;
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public override bool Grounded(float dt)
        {
            weightless = body != null && Mathf.Abs(body.gravityScale) < 1e-3f ? weightless + dt : 0;
            if (weightless > Above) return true;
            var b = whole;
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(Physics2D.GetLayerCollisionMask(layer));
            // Down to just under their feet and no further: a landing seen early is a place in the air.
            float lift = b.size.y * 0.05f, under = b.size.y * 0.02f + 2 * Physics2D.defaultContactOffset;
            for (int i = -1; i <= 1; i++)
            {
                var from = new Vector2(b.center.x + i * b.extents.x * 0.8f, b.min.y + lift);
                int n = Physics2D.Raycast(from, Vector2.down, filter, hits.All, lift + under);
                for (int k = 0; k < n && k < hits.All.Length; k++)
                {
                    var hit = hits.All[k];
                    // Their own shapes are no ground. The scene's topmost object may hold the level as well, or be a
                    // platform they ride: only what hangs under the player is theirs.
                    if (hit.normal.y > 0.5f && !hit.collider.transform.IsChildOf(root.transform)) return true;
                }
            }
            return false;
        }
    }
}
