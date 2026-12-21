// SPDX-License-Identifier: MIT
using Astra.Bridge;
using Astra.Sdk;
using UnityEngine;

namespace Astra.Unity
{
    /// <summary>A wall near her to rest at, her back to it: found with the game's own colliders.</summary>
    struct WallSpot
    {
        /// <summary>Where her feet go, and the way she faces there (off the wall).</summary>
        internal Vector3 At, Facing;
        /// <summary>It is tall enough to lean on standing.</summary>
        internal bool Tall;

        // The heights her back meets it at, sitting and standing, and half her back's width: at her authored size.
        const float Low = 0.35f, Mid = 0.8f, High = 1.25f, Half = 0.2f, Probe = 0.8f;

        /// <summary>
        /// The nearest one within <see cref="RestLaw.WallWithin"/> that is upright, still, and flat across her back at
        /// every height she touches it, with ground of her own height before it, not nearer
        /// <paramref name="player"/> than <paramref name="keep"/> (nor on the way there) nor farther than
        /// <paramref name="far"/>. A few dozen rays: asked only when she is about to sit down.
        /// </summary>
        internal static bool Find(FrameContext f, Footing feet, Vector3 her, Vector3 player, float scale, float keep, float far, float turn, out WallSpot spot)
        {
            spot = default;
            float best = float.MaxValue;
            for (int i = 0; i < 12; i++)
            {
                var dir = Quaternion.AngleAxis(turn + i * 30f, Vector3.up) * Vector3.forward;
                if (!f.Raycast(her + Vector3.up * (Mid * scale), dir, RestLaw.WallWithin * Mathf.Max(1, scale), out var hit) || hit.distance >= best) continue;
                var n = new Vector3(hit.normal.x, 0, hit.normal.z);
                if (Mathf.Abs(hit.normal.y) > 0.15f || n.sqrMagnitude < 0.5f || Compat.Moves(hit.collider)) continue;
                n.Normalize();
                var foot = new Vector3(hit.point.x, her.y, hit.point.z);
                if (!Flat(f, foot, n, Mid, scale) || !Flat(f, foot, n, Low, scale)) continue;
                var at = foot + n * (RestLaw.WallBack * scale);
                if (!f.SupportBelow(at + Vector3.up * 0.6f, 1.2f, feet.Radius, out var ground) || Mathf.Abs(ground.point.y - her.y) > 0.15f) continue;
                at.y = ground.point.y;
                var off = new Vector3(at.x - player.x, 0, at.z - player.z).magnitude;
                float apart = new Vector3(her.x - player.x, 0, her.z - player.z).magnitude;
                if (off > far || !StandLaw.StrollKeepsClear(StandLaw.Nearest(her.x, her.z, at.x, at.z, player.x, player.z), apart, keep)) continue;
                best = hit.distance;
                spot = new WallSpot { At = at, Facing = n, Tall = Flat(f, foot, n, High, scale) };
            }
            return best < float.MaxValue;
        }

        /// <summary>The wall runs straight across her back at <paramref name="height"/>.</summary>
        static bool Flat(FrameContext f, Vector3 foot, Vector3 n, float height, float scale)
        {
            var across = new Vector3(-n.z, 0, n.x) * (Half * scale);
            for (int side = -1; side <= 1; side++)
            {
                var from = foot + across * side + n * (Probe * scale) + Vector3.up * (height * scale);
                if (!f.Raycast(from, -n, (Probe + 0.3f) * scale, out var hit) || Mathf.Abs(hit.distance - Probe * scale) > RestLaw.WallFlat * scale) return false;
            }
            return true;
        }
    }
}
