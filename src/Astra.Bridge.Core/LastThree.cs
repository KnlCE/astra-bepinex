// SPDX-License-Identifier: MIT
namespace Astra.Bridge
{
    /// <summary>
    /// The last three readings of three channels and their median per channel: one reading that jumps (a
    /// picture caught mid-flash, a dark frame's noise) does not move what follows it.
    /// </summary>
    public sealed class LastThree
    {
        readonly double[,] held = new double[3, 3];
        int next;

        /// <summary>How many readings are held (0..3).</summary>
        public int Count { get; private set; }

        public void Add(double a, double b, double c)
        {
            held[next, 0] = a;
            held[next, 1] = b;
            held[next, 2] = c;
            next = (next + 1) % 3;
            if (Count < 3) Count++;
        }

        /// <summary>A reading that was refused counts as what holds now (the median; zeros when none is
        /// held): it never changes the median itself, but a lone reading that passes among refusals stays
        /// the minority. What moves the median has passed in two of the last three.</summary>
        public void Hold()
        {
            var m = Median();
            Add(m[0], m[1], m[2]);
        }

        public void Clear() => Count = next = 0;

        /// <summary>Three zeros held (Count 3): from here on, only what passes in two of the next three moves
        /// the median, the very first reading included (zero is neutral for a log gain).</summary>
        public void Neutral()
        {
            Clear();
            for (int i = 0; i < 3; i++) Add(0, 0, 0);
        }

        /// <summary>An empty hold, or (<paramref name="neutral"/>) one that starts at <see cref="Neutral"/>.</summary>
        public LastThree(bool neutral = false)
        {
            if (neutral) Neutral();
        }

        /// <summary>Per channel: the middle one of three, the mean of two, the one; zeros when none.</summary>
        public double[] Median()
        {
            var m = new double[3];
            for (int ch = 0; ch < 3; ch++)
            {
                if (Count == 1) m[ch] = held[(next + 2) % 3, ch];
                else if (Count == 2) m[ch] = 0.5 * (held[(next + 1) % 3, ch] + held[(next + 2) % 3, ch]);
                else if (Count == 3)
                {
                    double x = held[0, ch], y = held[1, ch], z = held[2, ch];
                    m[ch] = System.Math.Max(System.Math.Min(x, y), System.Math.Min(System.Math.Max(x, y), z));
                }
            }
            return m;
        }
    }
}
