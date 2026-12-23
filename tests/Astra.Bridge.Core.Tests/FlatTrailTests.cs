// SPDX-License-Identifier: MIT
using System;
using Xunit;

namespace Astra.Bridge.Tests
{
    public class FlatTrailTests
    {
        const float Dt = 1f / 60, Height = 1.5f, Keep = 2f, Start = 3f, Far = 40f;

        /// <summary>A player run along a floor by the test, with her behind.</summary>
        sealed class Run
        {
            public readonly FlatTrail Her = new FlatTrail();
            public float X, Y;
            public float Highest;
            public int Puts;

            public void Frame(bool grounded = true)
            {
                Her.Follow(X, Y, 0, grounded, Height, Keep, Start, Far, Dt);
                Highest = Math.Max(Highest, Her.Y);
                if (Her.Put) Puts++;
            }

            public void Walk(float to, float speed = 6)
            {
                float step = Math.Sign(to - X) * speed * Dt;
                for (int n = (int)Math.Round(Math.Abs((to - X) / step)); n > 0; n--)
                {
                    X += step;
                    Frame();
                }
            }

            public void Stand(float seconds)
            {
                for (int n = (int)(seconds / Dt); n > 0; n--) Frame();
            }

            /// <summary>An arc <paramref name="across"/> units long and 3 high, in 0.8 s; every frame looked at.</summary>
            public void Leap(float across, float rise = 0, Action each = null)
            {
                float x0 = X, y0 = Y;
                const int n = 48;
                for (int i = 1; i <= n; i++)
                {
                    float t = i / (float)n;
                    X = x0 + across * t;
                    Y = y0 + rise * t + 12 * t * (1 - t);
                    Frame(i == n);
                    each?.Invoke();
                }
            }
        }

        [Fact]
        public void She_walks_behind_and_waits_her_distance_away()
        {
            var r = new Run();
            r.Frame();
            Assert.True(r.Her.Put);
            r.Walk(20);
            Assert.True(r.Her.Moving);
            r.Stand(3);
            Assert.False(r.Her.Moving);
            Assert.InRange(r.X - r.Her.X, Keep - 0.5f, Keep + 0.01f);
            Assert.Equal(1, r.Puts);
        }

        [Fact]
        public void She_jumps_the_gap_they_jumped_and_only_after_they_landed()
        {
            var r = new Run();
            r.Frame();
            r.Walk(10);
            // The leap begins with her behind on the ground: until they land she may walk to its edge, no further.
            r.Leap(5, each: () => Assert.True(r.Y == 0 || r.Her.Y == 0));
            r.Walk(25);
            r.Stand(3);
            Assert.InRange(r.Highest, 2.7f, 3.01f);
            Assert.Equal(0, r.Her.Y, 3);
            Assert.False(r.Her.Airborne);
        }

        [Fact]
        public void She_never_stops_in_the_air()
        {
            // Wherever they stop after a leap, she comes to rest on the ground.
            for (float after = 0; after < 5; after += 0.25f)
            {
                var r = new Run();
                r.Frame();
                r.Walk(6);
                r.Leap(4, rise: 2);
                if (after > 0) r.Walk(r.X + after);
                r.Stand(3);
                Assert.False(r.Her.Moving);
                Assert.False(r.Her.Airborne);
                Assert.True(Math.Abs(r.Her.Y) < 0.01f || Math.Abs(r.Her.Y - 2) < 0.01f, $"after {after}: she is at height {r.Her.Y}");
            }
        }

        [Fact]
        public void She_stands_on_the_ground_though_they_were_called_landed_a_little_above_it()
        {
            for (float after = 0; after < 4; after += 0.1f)
            {
                var r = new Run();
                r.Frame();
                r.Walk(6);
                float x0 = r.X;
                for (int i = 1; i <= 48; i++)
                {
                    float t = i / 48f;
                    r.X = x0 + 5 * t;
                    r.Y = 12 * t * (1 - t);
                    r.Frame(r.Y < 0.3f);
                }
                if (after > 0) r.Walk(r.X + after);
                r.Stand(3);
                Assert.False(r.Her.Moving);
                Assert.True(Math.Abs(r.Her.Y) < 0.01f, $"after {after:0.0}: she is {r.Her.Y:0.000} above the ground");
            }
        }

        [Fact]
        public void She_does_not_land_on_them_but_waits_till_they_go_on()
        {
            var r = new Run();
            r.Frame();
            r.Walk(6);
            float x0 = r.X;
            for (int i = 1; i <= 48; i++)
            {
                float t = i / 48f;
                r.X = x0 + 5 * t;
                r.Y = 12 * t * (1 - t);
                r.Frame(i == 48);
            }
            r.Stand(5);
            Assert.False(r.Her.Moving);
            Assert.True(r.X - r.Her.X > 0.5f, $"she stands {r.X - r.Her.X:0.00} from them");
            Assert.True(Math.Abs(r.Her.Y) < 0.01f);
            r.Walk(r.X + 4);
            r.Stand(3);
            Assert.True(r.Her.X > x0 + 4.9f, $"she stayed at {r.Her.X:0.00}");
        }

        /// <summary>A game moves its player at the steps of its physics, not at every picture.</summary>
        [Theory]
        [InlineData(60, 50)]
        [InlineData(144, 50)]
        [InlineData(330, 50)]
        [InlineData(330, 330)]
        [InlineData(30, 50)]
        public void She_goes_evenly_whatever_the_frame_rate(int frames, int physics)
        {
            const float speed = 8.3f, height = 2.02f;
            var her = new FlatTrail();
            float dt = 1f / frames, was = 0, most = 0, least = float.MaxValue;
            for (int i = 0; i < frames * 6; i++)
            {
                float x = (float)Math.Floor((double)i / frames * physics) / physics * speed;
                her.Follow(x, 0, 0, true, height, 2.1f, 4.5f, 39, dt);
                float went = (her.X - was) / dt;
                was = her.X;
                if (i < frames * 2) continue;           // under way by now
                most = Math.Max(most, went);
                least = Math.Min(least, went);
            }
            Assert.True(most < speed * 1.7f && least > speed * 0.5f, $"she goes {least:0.0}..{most:0.0} a second beside {speed}");
        }

        [Fact]
        public void A_jump_on_the_spot_is_not_copied()
        {
            var r = new Run();
            r.Frame();
            r.Walk(10);
            r.Stand(3);
            float x = r.Her.X;
            for (int i = 0; i < 4; i++) r.Leap(0);
            r.Stand(1);
            Assert.Equal(x, r.Her.X, 3);
            Assert.Equal(0, r.Highest, 3);
        }

        [Fact]
        public void Coming_back_winds_the_way_up()
        {
            var r = new Run();
            r.Frame();
            r.Walk(10);
            r.Stand(3);
            float x = r.Her.X;
            r.Walk(12);
            r.Walk(x);
            Assert.InRange(r.Her.X, x - 0.01f, 12);
            r.Stand(2);
            Assert.True(r.Her.Left <= Start);
            // On past her: she turns after them.
            r.Walk(x - 10);
            r.Stand(3);
            Assert.InRange(r.Her.X - r.X, Keep - 0.5f, Keep + 0.01f);
        }

        [Fact]
        public void Another_room_puts_her_beside_them_once_they_stand()
        {
            var r = new Run();
            r.Frame();
            r.Walk(10);
            r.X = 200;
            r.Y = 50;
            r.Frame(grounded: false);
            Assert.Equal(1, r.Puts);
            r.Frame();
            Assert.Equal(2, r.Puts);
            Assert.Equal(200, r.Her.X, 3);
            Assert.Equal(50, r.Her.Y, 3);
        }

        [Fact]
        public void On_a_long_climb_she_comes_along_and_may_hang_where_they_do()
        {
            var r = new Run();
            r.Frame();
            r.Walk(5);
            for (int i = 0; i < 60 * 5; i++)
            {
                r.Y += 3 * Dt;
                r.Frame(grounded: false);
            }
            Assert.True(r.Her.Y > 5, $"she is at {r.Her.Y}");
            for (int i = 0; i < 60 * 3; i++) r.Frame(grounded: false);
            Assert.False(r.Her.Moving);
        }

        [Fact]
        public void She_catches_up_and_a_low_frame_rate_changes_nothing()
        {
            foreach (int every in new[] { 1, 4 })
            {
                var her = new FlatTrail();
                float x = 0, dt = Dt * every;
                her.Follow(0, 0, 0, true, Height, Keep, Start, Far, dt);
                for (int i = 0; i < 600 / every; i++)
                {
                    x += 6 * dt;
                    her.Follow(x, 0, 0, true, Height, Keep, Start, Far, dt);
                }
                Assert.InRange(x - her.X, Keep, Start + 1.5f);
            }
        }
    }
}
