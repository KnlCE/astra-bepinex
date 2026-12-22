// SPDX-License-Identifier: MIT
using Astra.Bridge;
using Astra.Sdk;
using UnityEngine;

namespace Astra.Unity
{
    /// <summary>Where she sits down: a wall near her, her back to it, or the open floor (<see cref="Room"/>). Found
    /// with the game's own colliders.</summary>
    struct WallSpot
    {
        /// <summary>Where her feet go, and the way she faces there (off the wall).</summary>
        internal Vector3 At, Facing;
        /// <summary>It is tall enough to lean on standing.</summary>
        internal bool Tall;

        // The heights her back meets it at, sitting and standing, and half her back's width: at her authored size.
        const float Low = 0.35f, Mid = 0.8f, High = 1.25f, Half = 0.2f, Probe = 0.8f;
        const int Rays = 24;

        /// <summary>
        /// One within <see cref="RestLaw.WallWithin"/>, a near one more often (<see cref="RestLaw.Take"/>), that is
        /// upright, still, and flat across her back at every height she touches it, with ground of her own height before it, not nearer
        /// <paramref name="player"/> than <paramref name="keep"/> (nor on the way there) nor farther than
        /// <paramref name="far"/>; <paramref name="reach"/> says whether she walks there. A few dozen rays: asked only
        /// when she is about to sit down.
        /// </summary>
        internal static bool Find(FrameContext f, Footing feet, Vector3 her, Vector3 player, float scale, float keep, float far, float turn, double roll, System.Func<Vector3, bool> reach, out WallSpot spot)
        {
            spot = default;
            var fit = new System.Collections.Generic.List<WallSpot>();
            var away = new System.Collections.Generic.List<float>();
            for (int i = 0; i < Rays; i++)
            {
                var dir = Quaternion.AngleAxis(turn + i * (360f / Rays), Vector3.up) * Vector3.forward;
                if (!f.Raycast(her + Vector3.up * (Mid * scale), dir, RestLaw.WallWithin * Mathf.Max(1, scale), out var hit)) continue;
                var n = new Vector3(hit.normal.x, 0, hit.normal.z);
                if (Mathf.Abs(hit.normal.y) > 0.15f || n.sqrMagnitude < 0.5f || Compat.Moves(hit.collider)) continue;
                n.Normalize();
                var foot = new Vector3(hit.point.x, her.y, hit.point.z);
                if (!Flat(f, foot, n, Mid, scale) || !Flat(f, foot, n, Low, scale)) continue;
                var at = foot + n * (RestLaw.WallBack * scale);
                if (!f.SupportBelow(at + Vector3.up * 0.6f, 1.2f, feet.Radius, out var ground) || Mathf.Abs(ground.point.y - her.y) > 0.15f) continue;
                at.y = ground.point.y;
                if (!Room(f, feet, at, n, scale)) continue;
                var off = new Vector3(at.x - player.x, 0, at.z - player.z).magnitude;
                float apart = new Vector3(her.x - player.x, 0, her.z - player.z).magnitude;
                if (off > far || !StandLaw.StrollKeepsClear(StandLaw.Nearest(her.x, her.z, at.x, at.z, player.x, player.z), apart, keep)) continue;
                if (!reach(at)) continue;
                fit.Add(new WallSpot { At = at, Facing = n, Tall = Flat(f, foot, n, High, scale) });
                away.Add(hit.distance);
            }
            int took = RestLaw.Take(away, roll);
            if (took < 0) return false;
            spot = fit[took];
            return true;
        }

        /// <summary>
        /// Room to sit at <paramref name="at"/> (her feet) facing <paramref name="facing"/>: the floor goes on under
        /// her legs and to her sides, about as high (not the lid of a box she strolled onto, not a kerb's edge), and
        /// nothing stands where her legs and her elbows go.
        /// </summary>
        internal static bool Room(FrameContext f, Footing feet, Vector3 at, Vector3 facing, float scale)
        {
            var across = new Vector3(facing.z, 0, -facing.x);
            for (int side = -1; side <= 1; side++)
                for (int row = 0; row < 3; row++)
                {
                    if (side != 0 && row == 2) continue; // her feet are the farthest, and in the middle
                    var off = across * (0.3f * scale * side) + facing * ((row == 2 ? 0.75f : 0.4f * row) * scale);
                    float slope = (0.04f + 0.2f * off.magnitude / scale) * scale;
                    if (!f.SupportBelow(at + off + Vector3.up * (0.6f * scale), 1.2f * scale, feet.Radius, out var ground) || Mathf.Abs(ground.point.y - at.y) > slope) return false;
                }
            const float Limb = 0.12f;
            Vector3 low = at + Vector3.up * (0.34f * scale), high = at + Vector3.up * (0.75f * scale);
            return !f.CapsuleCast(low, high, Limb * scale, facing, 0.6f * scale, out _)
                && !f.CapsuleCast(low, high, Limb * scale, across, 0.25f * scale, out _)
                && !f.CapsuleCast(low, high, Limb * scale, -across, 0.25f * scale, out _);
        }

        /// <summary>Room to lie at <paramref name="at"/> (her feet), as she lies: across the way she faced, on her back.</summary>
        internal static bool RoomToLie(FrameContext f, Footing feet, Vector3 at, Vector3 facing, float scale)
        {
            if (!Room(f, feet, at, facing, scale)) return false;
            var across = new Vector3(facing.z, 0, -facing.x);
            var middle = at + Vector3.up * (0.3f * scale);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int far = 1; far <= 2; far++)
                {
                    var on = at + across * (side * far * 0.5f * RestLaw.LieRoom * scale) + Vector3.up * (0.6f * scale);
                    if (!f.SupportBelow(on, 1.2f * scale, feet.Radius, out var ground) || Mathf.Abs(ground.point.y - at.y) > 0.06f * scale) return false;
                }
                if (f.CapsuleCast(middle, middle + facing * (0.2f * scale), 0.15f * scale, across * side, RestLaw.LieRoom * scale, out _)) return false;
            }
            return true;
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
