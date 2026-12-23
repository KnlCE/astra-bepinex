// SPDX-License-Identifier: MIT
using Astra.Bridge;
using Astra.Sdk;
using UnityEngine;

namespace Astra.Unity
{
    /// <summary>
    /// The stock follower of a 2D game: she goes the way the player went (<see cref="FlatTrail"/>). It asks the
    /// game for nothing but the player.
    /// </summary>
    sealed class FlatFollower : IBrain
    {
        readonly FlatTrail trail = new FlatTrail();
        GameObject of;
        /// <summary>The player's height, the last known.</summary>
        float height = 1.55f;
        /// <summary>Degrees she turns a second.</summary>
        const float Turn = 720f;

        public void Step(FrameContext f)
        {
            var her = f.Her;
            if (!(f.Player is PlayerInfo you)) return;
            if (you.Root != of || !her.Placed)
            {
                of = you.Root;
                trail.Clear();
            }
            // Distances by the player and not by her scale: a chibi made as tall as they are has a larger one.
            if (you.Height > 0) height = you.Height;
            float size = height / 1.55f;
            float keep = f.Follow.KeepDistance * size;
            trail.Follow(you.Feet.x, you.Feet.y, you.Feet.z, you.Grounded, height,
                keep, Mathf.Max(f.Follow.FollowStart * size, keep * 1.2f), f.Follow.TeleportDistance * size, f.DeltaTime);
            if (!trail.Known) return;
            var to = new Vector3(trail.X, trail.Y, trail.Z);
            var right = FollowBrain.Horizontal(f.Camera.transform.right).normalized;
            var toLens = -Vector3.Cross(right, Vector3.up);
            // Along the picture as she goes, half to the lens; standing, to the lens and a little to the player.
            float went = Vector3.Dot(to - her.Position, right), aside = Vector3.Dot(you.Feet - to, right);
            bool moves = trail.Moving && !trail.Put && Mathf.Abs(went) > 1e-5f;
            var face = moves ? right * Mathf.Sign(went) + toLens * 0.5f
                : trail.Moving ? her.Facing
                : toLens + right * (Mathf.Abs(aside) > 0.1f * height ? 0.35f * Mathf.Sign(aside) : 0);
            her.Facing = trail.Put || !her.Placed ? face.normalized
                : Vector3.RotateTowards(her.Facing, face.normalized, Turn * Mathf.Deg2Rad * f.DeltaTime, 1).normalized;
            her.Position = to;
            her.Up = null;
            her.Anchor = null;
            her.Carrier = null;
            her.Airborne = trail.Airborne;
            if (trail.Put) her.Cut();
            her.Placed = true;
        }
    }
}
