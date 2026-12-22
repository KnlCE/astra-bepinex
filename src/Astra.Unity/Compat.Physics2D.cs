// SPDX-License-Identifier: MIT
using System.Runtime.CompilerServices;
using UnityEngine;
#if IL2CPP
using Il2CppInterop.Runtime.InteropTypes.Arrays;
#endif

namespace Astra.Unity
{
    /// <summary>
    /// A player of a 2D game: the body Unity's 2D physics knows them by. Every use of that module is in this
    /// file, behind methods of their own: a build without it (most 3D games) fails only here, at the caller's
    /// <c>Feature</c>.
    /// </summary>
    sealed class Body2D
    {
        Rigidbody2D body;
        Collider2D shape;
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
            Collider2D shape = null;
            float most = 0;
            foreach (var c in go.GetComponents<Collider2D>())
            {
                if (c == null || !c.enabled || c.isTrigger) continue;
                float size = c.bounds.size.x * c.bounds.size.y;
                if (size <= most) continue;
                most = size;
                shape = c;
            }
            // The shape may be on a child (an animated body part); the rigidbody is what makes them a body.
            if (shape == null && body != null)
                foreach (var c in go.GetComponentsInChildren<Collider2D>())
                    if (c != null && c.enabled && !c.isTrigger) { shape = c; break; }
            return shape != null ? new Body2D { body = body, shape = shape } : null;
        }

        /// <summary>Still a body to follow (not destroyed with its scene).</summary>
        public bool Alive => shape != null;

        /// <summary>Their feet and height, from the shape they collide with.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void Read(out Vector3 feet, out float height)
        {
            var b = shape.bounds;
            feet = new Vector3(b.center.x, b.min.y, shape.transform.position.z);
            height = b.size.y;
        }

        /// <summary>They stand on something their layer collides with; or the game is seen from above.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public bool Grounded(float dt)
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
