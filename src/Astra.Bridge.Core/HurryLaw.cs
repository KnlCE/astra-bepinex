// SPDX-License-Identifier: MIT
using System;

namespace Astra.Bridge
{
    /// <summary>
    /// How much faster than her own run a her made small by the player goes when they leave her behind. A run at
    /// half her size is half as fast (<see cref="GaitLaw.PaceAt"/>), the player as fast as ever. So once she is far
    /// off she hurries until she is with them again, but only when that gets her there: after a player who runs faster than she can hurry she
    /// keeps her own pace, her legs no quicker than ever, and is put beside them as anyone left too far behind is.
    /// She catches up when they walk or stand.
    /// </summary>
    internal sealed class HurryLaw
    {
        /// <summary>At most this much faster than her run, and never past the run she has at 100 %.</summary>
        internal const float Most = 1.5f;
        /// <summary>It comes and goes by this a second at most: never a jerk in her stride.</summary>
        internal const float Eases = 0.4f;
        /// <summary>It gets her there when she is at least this much faster than they go (units/s, of her run).</summary>
        internal const float Gains = 0.1f;
        const float PaceTau = 0.35f, Cut = 40f;

        float pace, lastX, lastZ;
        bool seen, after;

        /// <summary>What her run is multiplied by now.</summary>
        internal float Now { get; private set; } = 1;

        /// <summary>One frame: her size <paramref name="size"/> as the player set it, the player at
        /// (<paramref name="x"/>, <paramref name="z"/>), she <paramref name="apart"/> units off, her own run
        /// <paramref name="run"/> units/s, where she comes along (<paramref name="start"/>) and where she is put
        /// beside them (<paramref name="far"/>).</summary>
        internal float Step(float size, float x, float z, float apart, float run, float start, float far, float dt)
        {
            if (!(dt > 0)) return Now;
            float dx = x - lastX, dz = z - lastZ, went = (float)Math.Sqrt(dx * dx + dz * dz) / dt;
            lastX = x;
            lastZ = z;
            // A cut (a load, a teleport) is no pace.
            if (seen && went < Cut) pace += (went - pace) * (1 - (float)Math.Exp(-dt / PaceTau));
            seen = !float.IsNaN(x) && !float.IsNaN(z);
            if (float.IsNaN(pace)) pace = 0;
            float want = 1;
            if (size > 0 && size < 1 && apart > 0 && run > 0)
            {
                float most = Math.Min(Most, 1 / size);
                // From twice where she comes along, all the way back to it: growing with the distance instead,
                // it left her trailing a walking player for good where the two paces met.
                if (apart > Math.Min(2 * Math.Max(0, start), far / 2)) after = true;
                else if (!(apart > start)) after = false;
                if (after && pace < run * (most - Gains)) want = most;
            }
            else after = false;
            float by = Eases * dt;
            Now += Math.Max(-by, Math.Min(by, want - Now));
            return Now;
        }
    }
}
