// SPDX-License-Identifier: MIT
using System;

namespace Astra.Bridge
{
    /// <summary>
    /// Her own moves of the last two frames, as the driver measures them after every brain's frame (on a
    /// carrier, on it): what a brain that takes her over walking takes her stride from
    /// (<c>Astra.Sdk.Gait.Moving</c>, <see cref="GaitLaw.Taken"/>). A frame in the air is no stride: a leap
    /// or a fall is not walked, and a brain that flies her (PEAK: a leap of up to 30 m in 0.6–1.9 s, at a
    /// steady speed over the ground) hands her back standing, not gliding on at the leap's speed.
    /// </summary>
    internal struct StrideLog
    {
        float lastX, lastZ, beforeX, beforeZ, at;
        int frame;

        /// <summary>One frame measured: her move (<paramref name="movedX"/>, <paramref name="movedZ"/>, units)
        /// over <paramref name="dt"/> seconds, frame <paramref name="now"/> at real time
        /// <paramref name="realNow"/>. No stride across a cut (a teleport, a carrier taken, left or switched),
        /// in the air, or from anything but a number; the frame before counts only when it was the frame just
        /// gone.</summary>
        internal void Record(int now, float realNow, float movedX, float movedZ, float dt, bool cut, bool airborne)
        {
            bool chained = frame == now - 1;
            beforeX = chained ? lastX : 0;
            beforeZ = chained ? lastZ : 0;
            bool none = cut || airborne || !(dt > 0) || float.IsNaN(movedX) || float.IsNaN(movedZ)
                || float.IsInfinity(movedX) || float.IsInfinity(movedZ);
            lastX = none ? 0 : movedX / dt;
            lastZ = none ? 0 : movedZ / dt;
            frame = now;
            at = realNow;
        }

        /// <summary>The stride she is in at frame <paramref name="now"/> (real time <paramref name="realNow"/>),
        /// her top speed <paramref name="top"/>: <see cref="GaitLaw.Taken"/> of the two frames logged.</summary>
        internal bool Take(float top, int now, float realNow, out float heading, out float speed) =>
            GaitLaw.Taken(lastX, lastZ, beforeX, beforeZ, top, now - frame, realNow - at, out heading, out speed);
    }
}
