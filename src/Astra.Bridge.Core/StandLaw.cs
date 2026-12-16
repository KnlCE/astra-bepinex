// SPDX-License-Identifier: MIT
using System;

namespace Astra.Bridge
{
    /// <summary>
    /// How she stands about (the stock follower's Idle): when she turns to you, and how long she looks at you
    /// before she strolls off. Here, away from UnityEngine, so that a test plays a stand through with her gait
    /// (<see cref="GaitLaw"/>).
    /// </summary>
    internal static class StandLaw
    {
        /// <summary>She turns to you once you are this far off her facing, degrees: sooner near you (you came up to
        /// her), later farther off...</summary>
        internal const float TurnNear = 12f, TurnFar = 35f;

        /// <summary>...and all the way round, to under this: stopping at the threshold had her turn again at your
        /// every step, left and right (PEAK).</summary>
        internal const float TurnDone = 3f;

        /// <summary>Turned to you, she looks at you at least this long (seconds) before she strolls off. A stroll
        /// due the moment after a turn to you set off the same way round from where the turn left her: the two were
        /// one turn of 200–310° in a second or so, and her body turned it all.</summary>
        internal const float LookBeforeStroll = 1.2f;

        /// <summary>A stroll's pace, units/s: a slow walk about a person who stands. At 1.1 to 1.9 it was a brisk
        /// walk round him (R.E.P.O.).</summary>
        internal const float StrollSlowest = 0.9f, StrollFastest = 1.3f;

        /// <summary>A stroll's way keeps this far outside your personal space, units.</summary>
        internal const float StrollClear = 0.2f;

        /// <summary>The nearest the leg from (<paramref name="ax"/>, <paramref name="az"/>) to
        /// (<paramref name="bx"/>, <paramref name="bz"/>) comes to (<paramref name="px"/>, <paramref name="pz"/>).</summary>
        internal static float Nearest(float ax, float az, float bx, float bz, float px, float pz)
        {
            float dx = bx - ax, dz = bz - az;
            float l2 = dx * dx + dz * dz;
            float t = l2 > 1e-8f ? Math.Max(0, Math.Min(1, ((px - ax) * dx + (pz - az) * dz) / l2)) : 0;
            float x = ax + dx * t - px, z = az + dz * t - pz;
            return (float)Math.Sqrt(x * x + z * z);
        }

        /// <summary>A stroll's way, its <paramref name="nearest"/> to you, keeps clear of you: never nearer than
        /// <paramref name="keep"/> (your personal space) and <see cref="StrollClear"/>, nor, from nearer than that,
        /// nearer than she stands now (<paramref name="startApart"/>: she walks off or round, never closer). Why: a
        /// spot out of your personal space on your far side had its way through it, and on that way what her
        /// steps took toward you was taken off each frame: she slid round you sideways, her stride cut.</summary>
        internal static bool StrollKeepsClear(float nearest, float startApart, float keep) =>
            nearest >= Math.Min(startApart, keep + StrollClear) - 0.05f;

        /// <summary>Whether she turns to you this frame, standing: you are <paramref name="off"/> degrees off her
        /// facing, <paramref name="near"/> her or not; <paramref name="lookingAround"/> (after a stroll) she does not
        /// start.</summary>
        internal static bool Turning(bool turning, float off, bool near, bool lookingAround) =>
            turning ? !(off < TurnDone) : off > (near ? TurnNear : TurnFar) && !lookingAround;

        /// <summary>How much longer (seconds) a stroll that is due waits: she last turned to you
        /// <paramref name="sinceTurned"/> seconds ago.</summary>
        internal static float StrollWait(float sinceTurned) =>
            sinceTurned >= LookBeforeStroll || !(sinceTurned >= 0) ? 0 : LookBeforeStroll - sinceTurned;
    }
}
