// SPDX-License-Identifier: MIT
using Astra.Bridge;
using Xunit;

public class RoomLawTests
{
    const float Keep = 1.6f, Start = 3.5f, Far = 30, Roam = 5;

    [Theory]
    [InlineData(1f)]
    [InlineData(0.99f)]
    [InlineData(0.5f)]
    [InlineData(0f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void At_100_percent_and_below_her_distances_are_what_the_game_set(float size)
    {
        float wider = RoomLaw.Wider(size, Start, Far);
        Assert.Equal(1f, wider);
        Assert.Equal(Roam, RoomLaw.Roam(Roam, Keep, wider));
        Assert.Equal(2f, RoomLaw.Beside(2f, wider, walled: true));
    }

    [Fact]
    public void Twice_as_big_she_stands_twice_as_far_and_strolls_on_as_wide_a_ring()
    {
        float wider = RoomLaw.Wider(2, Start, Far);
        Assert.Equal(2f, wider);
        Assert.Equal(Roam - Keep, RoomLaw.Roam(Roam, Keep, wider) - Keep * wider, 4);
        Assert.Equal(0f, RoomLaw.Roam(0, Keep, wider));
    }

    /// <summary>In a game that puts her beside the player from close by, she still sets off well before that.</summary>
    [Theory]
    [InlineData(20f)]
    [InlineData(8f)]
    [InlineData(6f)]
    [InlineData(4f)]
    [InlineData(1f)]
    public void She_sets_off_before_she_is_put_beside_the_player(float far)
    {
        float wider = RoomLaw.Wider(2, Start, far);
        Assert.InRange(wider, 1f, 2f);
        Assert.True(wider == 1 || Start * wider <= RoomLaw.OfFar * far + 1e-4f);
    }

    /// <summary>A small room: no place to stand as far off as she would at twice her size. Put as near as at 100 %,
    /// she is neither far enough to set off nor to be put beside the player again, so she stays; and the space
    /// she keeps does not send her anywhere: a halt inside it asks for no step.</summary>
    [Fact]
    public void In_a_small_room_she_is_put_as_near_as_ever_and_stays_there()
    {
        float wider = RoomLaw.Wider(2, Start, Far), keep = Keep * wider, start = Start * wider;
        float asked = System.Math.Max(keep * 1.3f, keep + (start - keep) * 0.5f);
        float put = asked / wider;
        Assert.Equal(System.Math.Max(Keep * 1.3f, Keep + (Start - Keep) * 0.5f), put, 4);
        Assert.True(put < start && put < Far);
        float speed = 0, change = 0;
        GaitLaw.HaltShort(ref speed, ref change, 0, put - keep, 1 / 60f);
        Assert.Equal(0f, speed);
    }

    [Fact]
    public void Beside_a_wall_her_place_is_as_near_as_at_100_percent()
    {
        Assert.Equal(2.4f, RoomLaw.Beside(4.8f, 2, walled: true), 4);
        Assert.Equal(4.8f, RoomLaw.Beside(4.8f, 2, walled: false), 4);
    }
}
