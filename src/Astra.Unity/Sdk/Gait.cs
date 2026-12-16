// SPDX-License-Identifier: MIT
using Astra.Bridge;
using UnityEngine;

namespace Astra.Sdk
{
    /// <summary>
    /// How she WALKS: her heading and speed change as a person's do. She picks up speed gently (a walk
    /// gently, a sprint harder: 1.5–3 units/s²), slows down quicker (4.5), turns at speed in an arc
    /// and slows into a sharp turn, and never overshoots the speed she wants. The stock follower walks
    /// by it; a brain that walks her itself — along a path, to a cart, into a fight — walks by it too,
    /// so she moves the same everywhere instead of keeping a speed from her first step.
    /// <code>
    /// Gait gait = Gait.Standing(f.Her.Facing);
    /// // every frame, toward the next corner of the path: past a corner slowed into its turn, at the last a stop
    /// var step = isLast
    ///     ? gait.Walk(f.Her.Position, corner, 2.5f, f.DeltaTime)
    ///     : gait.Walk(f.Her.Position, corner, cornerAfter, 2.5f, f.DeltaTime);
    /// f.Her.Position += step;   // or slide it along the game's colliders first
    /// if (gait.Speed > 0.05f)
    ///     f.Her.Facing = Vector3.RotateTowards(f.Her.Facing, gait.Direction, 4.7f * f.DeltaTime, 0f);
    /// </code>
    /// The same law drives her in Cyberpunk, The Witcher 3 and Unreal games. Only the horizontal
    /// plane is its: her height (ground, gravity, a fall) stays the brain's.
    /// </summary>
    public struct Gait
    {
        /// <summary>Within this of a stop <see cref="Walk(Vector3, Vector3, float, float, bool)"/> wants her
        /// standing; her gait brings her to a halt a few centimetres on.</summary>
        public const float ArrivedWithin = 0.3f;

        /// <summary>
        /// Her top speed in this world now, units per second: her run at its fastest (4 of her own metres a
        /// second) at her size, at most <see cref="FollowSettings.MaxSpeed"/>. Her gait never goes faster,
        /// whatever pace you ask (<see cref="Step"/>, <see cref="Walk(Vector3, Vector3, float, float, bool)"/>):
        /// a player who runs faster leaves her behind, and she catches up at it. A brain that moves her itself,
        /// not by a gait, moves her no faster than this either. Why: catching up a sprinting player she ran at
        /// 6.6 units/s, past what her run can be, and lunged with her feet dragged behind her.
        /// </summary>
        public static float Top => GaitLaw.Top;

        /// <summary>Where she is going: radians from +x toward +z.</summary>
        public float Heading;
        /// <summary>How fast, in units per second; never negative.</summary>
        public float Speed;
        /// <summary>How fast <see cref="Speed"/> is changing right now (units/s²): the ramp that sets
        /// her off without a jolt. Lower it to 0 when something stops her short (a wall).</summary>
        public float Change;

        /// <summary>A gait standing still, headed the way she faces: she sets off from there,
        /// turning on the spot first.</summary>
        public static Gait Standing(Vector3 facing) =>
            new Gait { Heading = Mathf.Atan2(facing.z, facing.x) };

        /// <summary>
        /// A gait in the stride she is in now, whoever walked her the frames before (the stock follower,
        /// another walk of the brain's): headed the way she went, as fast. Start a walk here, not
        /// <see cref="Standing"/>, when the brain takes her over from another: she carries on in her stride
        /// instead of stopping dead and setting off from nothing (R.E.P.O.: a walk back handed to the stock
        /// follower at 3 units/s). The foundation measures her own moves (on a <see cref="Her.Carrier"/>, on
        /// it); she stands after a cut, a placement (a frame's jump the frame before did not make), and a
        /// menu, a pause or a load (a move over 0.25 s or 3 frames old), and after a frame in the air (a
        /// leap or a fall is not walked: <see cref="Her.Airborne"/>). The stride is never faster than
        /// 1.25 × <see cref="FollowSettings.MaxSpeed"/>, nor than her run (<see cref="Top"/>).
        /// </summary>
        public static Gait Moving(FrameContext f)
        {
            var her = f.Her;
            return her.stride.Take(f.Follow.MaxSpeed, Time.frameCount, Time.realtimeSinceStartup, out float heading, out float speed)
                ? new Gait { Heading = heading, Speed = speed }
                : Standing(her.Facing);
        }

        /// <summary>The way she is going, horizontal, of length 1.</summary>
        public Vector3 Direction => new Vector3(Mathf.Cos(Heading), 0, Mathf.Sin(Heading));

        /// <summary>Her velocity: <see cref="Direction"/> × <see cref="Speed"/>.</summary>
        public Vector3 Velocity => Direction * Speed;

        /// <summary>One frame of her gait toward the velocity she wants (its horizontal part; zero:
        /// she wants to stand). Read <see cref="Velocity"/> after it.</summary>
        public void Step(Vector3 want, float dt) =>
            GaitLaw.Step(ref Heading, ref Speed, ref Change, want.x, want.z, dt);

        /// <summary>One frame of a walk from <paramref name="from"/> toward <paramref name="to"/> at
        /// <paramref name="pace"/> (units per second), slowing into a stop there when
        /// <paramref name="stopThere"/>. Returns her step, horizontal: add it to her position, or slide it
        /// along the game's colliders first. For a path's corner she walks on past, give the corner after
        /// it (<see cref="Walk(Vector3, Vector3, Vector3, float, float)"/>): with stopThere false and no
        /// more, she takes its turn at full pace.</summary>
        public Vector3 Walk(Vector3 from, Vector3 to, float pace, float dt, bool stopThere = true)
        {
            var way = new Vector3(to.x - from.x, 0, to.z - from.z);
            float d = way.magnitude;
            Vector3 want;
            if (stopThere)
                want = d > ArrivedWithin ? way / d * Mathf.Min(pace, ArriveSpeed(d) + 0.2f) : Vector3.zero;
            else
                want = d > 1e-3f ? way / d * pace : Direction * pace;
            Step(want, dt);
            return Velocity * dt;
        }

        /// <summary>One frame of a walk from <paramref name="from"/> toward a path's
        /// <paramref name="corner"/> she walks on past, to <paramref name="next"/>: at
        /// <paramref name="pace"/>, but no faster than <see cref="CornerPace"/>, so she slows into its turn
        /// as the stock follower does. For the path's last corner,
        /// <see cref="Walk(Vector3, Vector3, float, float, bool)"/> stops there.</summary>
        public Vector3 Walk(Vector3 from, Vector3 corner, Vector3 next, float pace, float dt) =>
            Walk(from, corner, Mathf.Min(pace, CornerPace(from, corner, next)), dt, stopThere: false);

        /// <summary>The fastest she walks from <paramref name="from"/> toward a path's
        /// <paramref name="corner"/> she walks on past, to <paramref name="next"/>: slowing as her gait
        /// does, she takes its turn at about a walk for a right angle (0.5 units/s turning back, 3 straight
        /// on), the stock follower's own cap. At speed her gait turns in an arc v²/4 wide: walked at full
        /// pace, a right angle swings her about a metre off the path, into a door's jamb.</summary>
        public float CornerPace(Vector3 from, Vector3 corner, Vector3 next) =>
            PathLaw.CornerPace(Speed, from.x, from.z, corner.x, corner.z, next.x, next.z);

        /// <summary>The speed at which she slows into a stop <paramref name="left"/> units on, begun her
        /// gait's own lag earlier: cap the speed you want at it (plus a little) to walk up to a spot
        /// without running past it.</summary>
        public float ArriveSpeed(float left) => GaitLaw.ArriveSpeed(Speed, left);

        /// <summary>Stand still at once (a teleport, a seat, a hold): heading kept.</summary>
        public void Stop() => Speed = Change = 0;
    }
}
