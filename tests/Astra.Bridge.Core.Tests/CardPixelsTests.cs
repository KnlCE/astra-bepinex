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

        /// <summary>The ring's frame may be written anew while it is read: a torn picture is thrown away after, but
        /// reading it must not fail (a failure switches the card off for the session).</summary>
        [Fact]
        public unsafe void A_picture_written_while_it_is_read_does_not_fail()
        {
            const int W = 64, H = 64;
            var from = new byte[W * H * 4];
            var to = new byte[from.Length];
            bool stop = false;
            var engine = new System.Threading.Thread(() =>
            {
                for (byte a = 0; !System.Threading.Volatile.Read(ref stop); a ^= 1)
                    for (int i = 3; i < from.Length; i += 4) System.Threading.Volatile.Write(ref from[i], a);
            });
            engine.Start();
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                fixed (byte* f = from, t = to)
                    while (clock.ElapsedMilliseconds < 300) CardPixels.Straight(f, t, W, H);
            }
            finally
            {
                System.Threading.Volatile.Write(ref stop, true);
                engine.Join();
            }
        }

        [Fact]
        public void A_clear_texel_has_no_colour_and_a_solid_one_keeps_its_own()
        {
            Assert.Equal(0u, CardPixels.Straight(0x00ffffff));
            Assert.Equal(0x123456u, CardPixels.Straight(0xff123456));
            Assert.Equal(0xffffffu, CardPixels.Straight(0x01020202));
        }
    }
}
