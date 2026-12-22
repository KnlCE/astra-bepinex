// SPDX-License-Identifier: MIT
using Xunit;

namespace Astra.Bridge.Tests
{
    public class FlatLookTests
    {
        [Fact]
        public void A_curtain_hung_on_the_player_is_not_their_body()
        {
            var look = FlatLook.At(0.5f, 1.28f);
            Assert.True(look.Better(0.4f, 0.4f));   // a hand
            Assert.False(look.Better(60, 40));      // a black screen over everything
            Assert.True(look.Better(1.1f, 2.2f));   // the body, taller than its shape
            Assert.False(look.Better(0.6f, 0.6f));  // a spark
        }

        [Fact]
        public void With_no_shape_known_the_largest_part_is_the_body()
        {
            var look = FlatLook.At(0, 0);
            Assert.True(look.Better(1, 2));
            Assert.True(look.Better(3, 5));
        }

        [Fact]
        public void The_height_is_the_pictures_and_does_not_change_with_the_pose()
        {
            float tall = FlatLook.Tall(0, 2.27f, 1.28f);
            Assert.Equal(2.27f, tall);
            Assert.Equal(2.27f, FlatLook.Tall(tall, 1.7f, 1.28f));  // crouched
            Assert.Equal(2.56f, FlatLook.Tall(tall, 9f, 1.28f));    // an effect drawn with them
            Assert.Equal(1.28f, FlatLook.Tall(0, 0.9f, 1.28f));     // a picture lower than the shape
        }

        [Fact]
        public void Her_own_height_is_the_first_pictures_until_another_character_stands_there()
        {
            var her = new FlatLook.Drawn();
            her.See(0, true, 0);                                    // an empty picture says nothing
            Assert.Equal(0, her.Tall);
            her.See(0.6f, true, 0);
            Assert.Equal(0.6f, her.Tall);
            for (double t = 0; t < 5; t += 0.02) her.See(t % 1 < 0.5 ? 0.61f : 0.8f, true, t);  // a hop as she stands
            for (double t = 5; t < 9; t += 0.02) her.See(0.8f, false, t);                         // arms up as she runs
            Assert.Equal(0.6f, her.Tall);
            for (double t = 9; t < 11; t += 0.02) her.See(1, true, t);
            Assert.Equal(1, her.Tall);
        }

        [Fact]
        public void The_height_is_read_only_while_they_stand_and_not_at_a_take_off_or_a_landing()
        {
            const float dt = 1 / 60f;
            var calm = new FlatLook.Calm();
            bool any = false;
            for (int i = 0; i <= 60; i++)
            {
                float t = i / 60f, y = 12 * t * (1 - t);
                any |= calm.Step(y, y < 0.3f, 1.6f, dt);    // called standing a little above the ground too
            }
            Assert.False(any);
            for (int i = 0; i < 20; i++) any |= calm.Step(0, true, 1.6f, dt);
            Assert.True(any);
        }
    }
}
