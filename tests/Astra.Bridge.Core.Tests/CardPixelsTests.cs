// SPDX-License-Identifier: MIT
using Xunit;

namespace Astra.Bridge.Tests
{
    public class CardPixelsTests
    {
        [Fact]
        public unsafe void Colour_is_straight_the_rows_turn_over_and_an_edge_keeps_her_colour()
        {
            // 2 × 3: a half-clear orange over a solid one, beside nothing; nothing near her at the bottom.
            byte[] from =
            {
                100, 50, 0, 128, 0, 0, 0, 0,
                200, 100, 0, 255, 0, 0, 0, 0,
                0, 0, 0, 0, 0, 0, 0, 0,
            };
            var to = new byte[from.Length];
            fixed (byte* f = from, t = to) CardPixels.Straight(f, t, 2, 3);
            Assert.Equal(new byte[] { 200, 100, 0, 0, 0, 0, 0, 0 }, to[0..8]);   // the bottom row, first now
            Assert.Equal(new byte[] { 200, 100, 0, 255, 200, 100, 0, 0 }, to[8..16]);
            Assert.Equal(new byte[] { 199, 100, 0, 128, 199, 100, 0, 0 }, to[16..24]);
        }
    }
}
