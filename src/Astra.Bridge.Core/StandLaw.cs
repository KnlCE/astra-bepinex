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
