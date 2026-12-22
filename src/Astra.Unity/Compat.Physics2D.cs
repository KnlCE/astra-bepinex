// SPDX-License-Identifier: MIT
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
        Collider2D shape;
        float lookAgain;
        float weightless;
        readonly Hits hits = new Hits();

        /// <summary>The ray's answers, an il2cpp array under IL2CPP (a managed one would be copied and lost).</summary>
        sealed class Hits
        {
#if IL2CPP
            public readonly Il2CppStructArray<RaycastHit2D> All = new Il2CppStructArray<RaycastHit2D>(4);
#else
            public readonly RaycastHit2D[] All = new RaycastHit2D[4];
#endif
        }

        /// <summary>No gravity on them for this long is a view from above: they are always on the ground, s. A dash
        /// lifts gravity for a moment too.</summary>
        const float Above = 3f;

        /// <summary><paramref name="go"/>'s 2D body, or null: it has none, or a 3D one as well.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Body2D Of(GameObject go)
        {
            if (go == null || !Compat.Exists<Collider2D>()) return null;
            var body = Compat.Get<Rigidbody2D>(go);
            var shape = Shape(go, body);
            return shape != null ? new Body2D { root = go, body = body, shape = shape } : null;
        }

        /// <summary><paramref name="go"/> itself is a body of 2D physics, its shape switched on or not.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool On(GameObject go) => go != null && Compat.Exists<Collider2D>()
            && (Compat.Get<Rigidbody2D>(go) != null || Compat.Get<Collider2D>(go) != null);

        /// <summary>A shape that says where they are: switched off, on an inactive object or out of the physics it
        /// has empty bounds, at the world's origin.</summary>
        static bool Usable(Collider2D c) => c != null && c.isActiveAndEnabled && !c.isTrigger && c.bounds.size.y > 0;

        /// <summary>The biggest shape of theirs in use now, or null.</summary>
        static Collider2D Shape(GameObject go, Rigidbody2D body)
        {
            Collider2D shape = null;
            float most = 0;
            foreach (var c in go.GetComponents<Collider2D>())
            {
                if (!Usable(c)) continue;
                float size = c.bounds.size.x * c.bounds.size.y;
                if (size <= most) continue;
                most = size;
                shape = c;
            }
            // The shape may be on a child (an animated body part); the rigidbody is what makes them a body.
            if (shape == null && body != null)
                foreach (var c in go.GetComponentsInChildren<Collider2D>())
                    if (Usable(c)) { shape = c; break; }
            return shape;
        }

        public override bool Alive => root != null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public override bool Read(out Vector3 feet, out float height)
        {
            feet = default;
            height = 0;
            if (!Usable(shape))
            {
                // Another one took over (a crouch's for a standing one's): at once. None at all: a few looks a second.
                if (Time.unscaledTime < lookAgain) return false;
                var other = Shape(root, body);
                if (other == null)
                {
                    lookAgain = Time.unscaledTime + 0.1f;
                    return false;
                }
                shape = other;
            }
            var b = shape.bounds;
            feet = new Vector3(b.center.x, b.min.y, shape.transform.position.z);
            height = b.size.y;
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public override bool Grounded(float dt)
        {
            weightless = body != null && Mathf.Abs(body.gravityScale) < 1e-3f ? weightless + dt : 0;
            if (weightless > Above) return true;
            var b = shape.bounds;
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(Physics2D.GetLayerCollisionMask(shape.gameObject.layer));
            // Down to just under their feet and no further: a landing seen early is a place in the air.
            float lift = b.size.y * 0.05f, under = b.size.y * 0.02f + 2 * Physics2D.defaultContactOffset;
            for (int i = -1; i <= 1; i++)
            {
                var from = new Vector2(b.center.x + i * b.extents.x * 0.8f, b.min.y + lift);
                int n = Physics2D.Raycast(from, Vector2.down, filter, hits.All, lift + under);
                for (int k = 0; k < n && k < hits.All.Length; k++)
                {
                    var hit = hits.All[k];
                    if (hit.normal.y > 0.5f && !hit.collider.transform.IsChildOf(shape.transform.root)) return true;
                }
            }
            return false;
        }
    }
}
