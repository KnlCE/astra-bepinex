// SPDX-License-Identifier: MIT
using System;

namespace Astra.Bridge
{
    /// <summary>
    /// A game's lamp as the engine draws it on her: per pixel, its intensity × <see cref="Window"/>(distance,
    /// range) / distance², to zero at the range. A pipeline whose lamps fade the same way (URP, HDRP's usual)
    /// is sent its own range. One with the plain inverse square up to a hard cut (HDRP with a light's range
    /// attenuation off) is sent twice its range: across [0, range] the engine's window over twice the range
    /// stays within 0.88..1, so its light falls off as that lamp's all over her. Sent with its own range, the
    /// window near the range is steep, and set to match at her chest the near side of her came out many
    /// times brighter and the far side black. Plain arithmetic, so the tests run it.
    /// </summary>
    internal static class LampLaw
    {
        /// <summary>The engine's window: the inverse square reaches zero at <paramref name="range"/>.</summary>
        internal static float Window(float d, float range)
        {
            if (!(range > 0)) return 0;
            float q = d / range;
            float w = 1 - q * q * q * q;
            if (w <= 0) return 0;
            if (w > 1) w = 1;
            return w * w;
        }

        /// <summary>The range sent for a lamp of <paramref name="range"/>: its own when its pipeline fades it to
        /// zero there as the engine does (<paramref name="fades"/>), else twice it.</summary>
        internal static float SentRange(float range, bool fades) => fades ? range : 2 * range;

        /// <summary>
        /// The intensity to send so the engine gives at distance <paramref name="d"/> what the pipeline gives
        /// there (<paramref name="delivered"/>, per unit of the lamp's own), with <paramref name="sentRange"/> sent:
        /// 0 where the engine's window has closed (nothing to send).
        /// </summary>
        internal static float Intensity(float delivered, float d, float sentRange)
        {
            float w = Window(d, sentRange);
            if (w <= 1e-4f) return 0;
            return delivered * Math.Max(d * d, 1e-4f) / w;
        }

        /// <summary>What the engine gives at <paramref name="d"/> from a lamp sent with
        /// <paramref name="intensity"/> and <paramref name="sentRange"/>.</summary>
        internal static float Engine(float intensity, float d, float sentRange) =>
            intensity * Window(d, sentRange) / Math.Max(d * d, 1e-4f);
    }
}
