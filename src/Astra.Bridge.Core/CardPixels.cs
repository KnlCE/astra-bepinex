// SPDX-License-Identifier: MIT
using System;

namespace Astra.Bridge
{
    /// <summary>
    /// Her picture as a game's SPRITE takes it. The ring's colour is premultiplied in display space, rows
    /// top-down; Unity's sprite shader wants straight colour (it multiplies by alpha itself) and its textures
    /// start at the bottom. A see-through texel beside her takes her colour, so that a filtered edge does not
    /// blend toward black.
    /// </summary>
    internal static class CardPixels
    {
        /// <summary>The first row with something of her in it, from the top; <paramref name="h"/> for none.</summary>
        internal static unsafe int Top(byte* from, int w, int h)
        {
            for (int y = 0; y < h; y++)
            {
                byte* a = from + (long)y * w * 4 + 3;
                int solid = 0;
                for (int x = 0; x < w; x++, a += 4)
                    if (*a >= 128 && ++solid > 1) return y;
            }
            return h;
        }

        internal static unsafe void Straight(byte* from, byte* to, int w, int h)
        {
            for (int y = 0; y < h; y++)
            {
                byte* s = from + (long)y * w * 4;
                byte* d = to + (long)(h - 1 - y) * w * 4;
                for (int x = 0; x < w; x++, s += 4, d += 4)
                {
                    int a = s[3];
                    if (a == 255)
                    {
                        *(uint*)d = *(uint*)s;
                        continue;
                    }
                    byte* c = s;
                    if (a == 0)
                    {
                        c = x > 0 && s[-1] != 0 ? s - 4
                            : x < w - 1 && s[7] != 0 ? s + 4
                            : y > 0 && s[3 - w * 4] != 0 ? s - w * 4
                            : y < h - 1 && s[3 + w * 4] != 0 ? s + w * 4 : null;
                        if (c == null)
                        {
                            *(uint*)d = 0;
                            continue;
                        }
                    }
                    int of = c[3];
                    d[0] = One(c[0], of);
                    d[1] = One(c[1], of);
                    d[2] = One(c[2], of);
                    d[3] = (byte)a;
                }
            }
        }

        static byte One(int c, int a) => (byte)Math.Min(255, (c * 255 + a / 2) / a);
    }
}
