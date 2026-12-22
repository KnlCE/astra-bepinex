// SPDX-License-Identifier: MIT
namespace Astra.Bridge
{
    /// <summary>
    /// How often a read of the game's picture that WAITS for the GPU may run (Unity's <c>ReadPixels</c>, in a
    /// build without a read that does not): every <see cref="Base"/> seconds while it costs little; twice as
    /// seldom, up to <see cref="Longest"/>, each time it held the frame past <see cref="Slow"/>; given up after
    /// <see cref="GiveUpAfter"/> reads in a row that held it past <see cref="Stall"/> — a game bound by its GPU
    /// would hitch at each one.
    /// </summary>
    public static class ReadPace
    {
        /// <summary>Seconds between reads while they cost little, and the longest the pace backs off to.</summary>
        public const float Base = 2f, Longest = 16f;

        /// <summary>Milliseconds: past <see cref="Slow"/> the next read waits twice as long; past
        /// <see cref="Stall"/> (about a frame at 60 fps) the read counts toward giving up.</summary>
        public const double Slow = 4, Stall = 16;

        /// <summary>Reads in a row past <see cref="Stall"/> before the reading stops.</summary>
        public const int GiveUpAfter = 3;

        /// <summary>The seconds until the next read after one that took <paramref name="ms"/>, from the pace
        /// <paramref name="every"/> it ran at; <see cref="float.PositiveInfinity"/> = stop reading.
        /// <paramref name="stalls"/> counts the reads in a row past <see cref="Stall"/>.</summary>
        public static float Next(float every, double ms, ref int stalls)
        {
            stalls = ms > Stall ? stalls + 1 : 0;
            if (stalls >= GiveUpAfter) return float.PositiveInfinity;
            if (ms > Slow) return System.Math.Min(Longest, System.Math.Max(Base, every) * 2);
            if (ms <= Slow / 2) return System.Math.Max(Base, every / 2);
            return System.Math.Max(Base, every);
        }
    }
}
