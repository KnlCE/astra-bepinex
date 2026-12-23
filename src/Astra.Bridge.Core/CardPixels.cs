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
                uint* s = (uint*)from + (long)y * w;
                uint* d = (uint*)to + (long)(h - 1 - y) * w;
                for (int x = 0; x < w; x++, s++, d++)
                {
                    // Each texel is read once: the engine may be writing this very frame (it is thrown away after,
                    // when the ring says so), and a second look at an alpha may find another one.
                    uint own = *s, of = own;
                    if (own >> 24 == 0)
                    {
                        of = x > 0 ? s[-1] : 0;
                        if (of >> 24 == 0 && x < w - 1) of = s[1];
                        if (of >> 24 == 0 && y > 0) of = s[-w];
                        if (of >> 24 == 0 && y < h - 1) of = s[w];
                    }
                    *d = Straight(of) | (own & 0xff000000);
                }
            }
        }

        /// <summary>The straight colour of a premultiplied texel, without its alpha; nothing for a clear one.</summary>
        internal static uint Straight(uint texel)
        {
            uint a = texel >> 24;
            if (a == 0) return 0;
            if (a == 255) return texel & 0xffffff;
            return One(texel & 255, a) | One(texel >> 8 & 255, a) << 8 | One(texel >> 16 & 255, a) << 16;
        }

        static uint One(uint c, uint a) => Math.Min(255, (c * 255 + a / 2) / a);
    }
}
