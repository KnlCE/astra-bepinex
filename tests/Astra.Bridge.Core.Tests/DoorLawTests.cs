// SPDX-License-Identifier: MIT
using Astra.Bridge;
using Xunit;

/// <summary>
/// <see cref="DoorLaw"/>: a closed door on her way is walked up to, stood at as long as the game says, opened once,
/// and walked through only once it is open. One she may not open, or that does not open in time, is a wall she
/// stands before; it never turns open by itself, and it is asked again only after a while. A door opened by
/// someone else is walked through at once.
/// </summary>
public class DoorLawTests
{
    const float Dt = 0.05f;

    static DoorLaw Closed()
    {
        var law = new DoorLaw();
        law.Looked(found: true, same: false, isOpen: false);
        return law;
    }

    [Fact]
    public void She_walks_up_stands_opens_once_and_goes_through_once_it_is_open()
    {
        var law = Closed();
        Assert.Equal(DoorPhase.ToDoor, law.Phase);
        // Far off, or still walking: not at it yet.
        law.Tick(Dt, 3f, 1.4f, false, out bool arrived, out _);
        Assert.False(arrived);
        law.Tick(Dt, 0.4f, 0.5f, false, out arrived, out _);
        Assert.False(arrived);
        // At it and still: the game is asked, and she stands a second.
        law.Tick(Dt, 0.4f, 0.05f, false, out arrived, out bool openNow);
        Assert.True(arrived);
        Assert.False(openNow);
        Assert.Equal(DoorPhase.Stand, law.Asked(mayOpen: true, standSeconds: 1f));
        int opened = 0;
        for (int i = 0; i < 19; i++)
        {
            law.Tick(Dt, 0.3f, 0f, false, out _, out openNow);
            if (openNow) opened++;
        }
        Assert.Equal(0, opened);
        Assert.Equal(DoorPhase.Stand, law.Phase);
        // A second stood: opened, once.
        for (int i = 0; i < 10; i++)
        {
            law.Tick(Dt, 0.3f, 0f, false, out _, out openNow);
            if (openNow) opened++;
        }
        Assert.Equal(1, opened);
        Assert.Equal(DoorPhase.Opening, law.Phase);
        // Open: on through it.
        Assert.Equal(DoorPhase.Open, law.Tick(Dt, 0.3f, 0f, true, out _, out _));
        Assert.True(law.Looks);
    }

    [Fact]
    public void A_door_she_may_not_open_is_a_wall_that_never_turns_open_by_itself()
    {
        var law = Closed();
        law.Tick(Dt, 0.2f, 0f, false, out bool arrived, out _);
        Assert.True(arrived);
        Assert.Equal(DoorPhase.Wall, law.Asked(mayOpen: false, standSeconds: 1f));
        // Standing before it for nearly as long as a wall lasts: a wall all along, never opened.
        float t = 0;
        while (t < DoorLaw.WallFor - 0.2f)
        {
            Assert.Equal(DoorPhase.Wall, law.Tick(Dt, 0.2f, 0f, false, out arrived, out bool openNow));
            Assert.False(openNow);
            Assert.False(arrived);
            t += Dt;
        }
        Assert.False(law.Looks);
        // After it: asked again, as she is before it already.
        for (int i = 0; i < 10; i++) law.Tick(Dt, 0.2f, 0f, false, out _, out _);
        Assert.Equal(DoorPhase.ToDoor, law.Phase);
        law.Tick(Dt, 0.2f, 0f, false, out arrived, out _);
        Assert.True(arrived);
        Assert.Equal(DoorPhase.Wall, law.Asked(mayOpen: false, standSeconds: 1f));
    }

    [Fact]
    public void A_door_that_does_not_open_in_time_is_a_wall()
    {
        var law = Closed();
        law.Tick(Dt, 0.2f, 0f, false, out _, out _);
        law.Asked(true, 0f);
        law.Tick(Dt, 0.2f, 0f, false, out _, out bool openNow);
        Assert.True(openNow);
        float t = 0;
        while (t <= DoorLaw.OpenLimit - Dt)
        {
            Assert.Equal(DoorPhase.Opening, law.Tick(Dt, 0.2f, 0f, false, out _, out openNow));
            Assert.False(openNow);
            t += Dt;
        }
        for (int i = 0; i < 3; i++) law.Tick(Dt, 0.2f, 0f, false, out _, out _);
        Assert.Equal(DoorPhase.Wall, law.Phase);
    }

    [Fact]
    public void A_door_someone_else_opened_is_walked_through_at_once()
    {
        // Walking up to it.
        var law = Closed();
        Assert.Equal(DoorPhase.Open, law.Tick(Dt, 2f, 1.4f, true, out bool arrived, out bool openNow));
        Assert.False(arrived);
        Assert.False(openNow);
        // Standing at it.
        law = Closed();
        law.Tick(Dt, 0.2f, 0f, false, out _, out _);
        law.Asked(true, 1f);
        Assert.Equal(DoorPhase.Open, law.Tick(Dt, 0.2f, 0f, true, out _, out openNow));
        Assert.False(openNow);
        // Before it as a wall.
        law = Closed();
        law.Tick(Dt, 0.2f, 0f, false, out _, out _);
        law.Asked(false, 1f);
        Assert.Equal(DoorPhase.Open, law.Tick(Dt, 0.2f, 0f, true, out _, out _));
        // Found open already: on through it.
        law = new DoorLaw();
        law.Looked(true, false, isOpen: true);
        Assert.Equal(DoorPhase.Open, law.Phase);
    }

    [Fact]
    public void An_open_door_found_shut_again_is_walked_up_to_again()
    {
        var law = new DoorLaw();
        law.Looked(found: true, same: false, isOpen: true);
        Assert.Equal(DoorPhase.Open, law.Phase);
        // Still open on the next look: on.
        law.Looked(found: true, same: true, isOpen: true);
        Assert.Equal(DoorPhase.Open, law.Phase);
        // Someone closed it before she went through: up to it again, never through it shut.
        law.Looked(found: true, same: true, isOpen: false);
        Assert.Equal(DoorPhase.ToDoor, law.Phase);
        law.Tick(Dt, 0.3f, 0f, false, out bool arrived, out _);
        Assert.True(arrived);
    }

    [Fact]
    public void Her_stand_is_the_games_up_to_a_limit()
    {
        var law = Closed();
        law.Tick(Dt, 0.2f, 0f, false, out _, out _);
        law.Asked(true, 60f);
        int frames = 0;
        bool openNow = false;
        while (!openNow && frames < 1000)
        {
            law.Tick(Dt, 0.2f, 0f, false, out _, out openNow);
            frames++;
        }
        Assert.InRange(frames * Dt, DoorLaw.StandMax - Dt, DoorLaw.StandMax + 2 * Dt);
        // No stand given (NaN): she opens it at once.
        law = Closed();
        law.Tick(Dt, 0.2f, 0f, false, out _, out _);
        law.Asked(true, float.NaN);
        law.Tick(Dt, 0.2f, 0f, false, out _, out openNow);
        Assert.True(openNow);
    }

    [Fact]
    public void The_door_held_follows_the_leg()
    {
        var law = Closed();
        // The same door seen again: kept where she is with it.
        law.Tick(Dt, 0.2f, 0f, false, out _, out _);
        law.Asked(true, 1f);
        law.Looked(true, same: true, isOpen: false);
        Assert.Equal(DoorPhase.Stand, law.Phase);
        // Walking on through it, past it: none held.
        law = new DoorLaw();
        law.Looked(true, false, true);
        law.Looked(false, false, false);
        Assert.Equal(DoorPhase.None, law.Phase);
        // Walking up to one, the leg moved to another: that one from the start.
        law = Closed();
        law.Tick(Dt, 4f, 1.4f, false, out _, out _);
        law.Looked(true, same: false, isOpen: false);
        Assert.Equal(DoorPhase.ToDoor, law.Phase);
        // Walking up to one and near it, a look that misses it keeps it; farther off, it is let go.
        law = Closed();
        law.Looked(false, false, false, toSpot: 1.0f);
        Assert.Equal(DoorPhase.ToDoor, law.Phase);
        law.Looked(false, false, false, toSpot: DoorLaw.KeepWithin + 1f);
        Assert.Equal(DoorPhase.None, law.Phase);
        // Near it, but the leg turned away from it (you went back): let go; at it, kept whichever way.
        law = Closed();
        law.Looked(false, false, false, toSpot: 2f, byLeg: false);
        Assert.Equal(DoorPhase.None, law.Phase);
        law = Closed();
        law.Looked(false, false, false, toSpot: DoorLaw.KeepBy - 0.2f, byLeg: false);
        Assert.Equal(DoorPhase.ToDoor, law.Phase);
        // A wall is kept while it lasts, even when a look misses it.
        law = Closed();
        law.Tick(Dt, 0.2f, 0f, false, out _, out _);
        law.Asked(false, 0f);
        law.Looked(false, false, false);
        Assert.Equal(DoorPhase.Wall, law.Phase);
        // A new walk lets everything go.
        law.Reset();
        Assert.False(law.Holds);
    }

    [Fact]
    public void A_door_with_a_spot_that_is_not_a_number_is_not_placed_and_would_never_be_reached()
    {
        Assert.True(DoorLaw.Placed(1f, 0f, -2f));
        Assert.False(DoorLaw.Placed(float.NaN, 0f, 0f));
        Assert.False(DoorLaw.Placed(0f, float.PositiveInfinity, 0f));
        Assert.False(DoorLaw.Placed(0f, 0f, float.NegativeInfinity));
        // Why DoorWay leaves such a hint out: held, the door is walked to for good.
        var law = Closed();
        for (int i = 0; i < 200; i++)
        {
            law.Tick(Dt, float.NaN, 0f, false, out bool arrived, out _);
            Assert.False(arrived);
        }
        Assert.Equal(DoorPhase.ToDoor, law.Phase);
    }

    [Fact]
    public void A_walk_that_does_not_open_doors_never_opens_one_even_if_it_stopped_opening_while_she_stood_there()
    {
        // Come to it on a walk that does not open doors: a wall, whatever the game says.
        var law = Closed();
        law.Opens = false;
        law.Tick(Dt, 0.3f, 0f, false, out bool arrived, out _);
        Assert.True(arrived);
        Assert.Equal(DoorPhase.Wall, law.Asked(mayOpen: true, standSeconds: 0.5f));

        // Standing at it to open it, and the walk stops opening doors: never opened, a wall.
        law = Closed();
        law.Tick(Dt, 0.3f, 0f, false, out arrived, out _);
        Assert.Equal(DoorPhase.Stand, law.Asked(mayOpen: true, standSeconds: 0.5f));
        law.Opens = false;
        for (int i = 0; i < 40; i++)
        {
            law.Tick(Dt, 0.3f, 0f, false, out _, out bool openNow);
            Assert.False(openNow);
        }
        Assert.Equal(DoorPhase.Wall, law.Phase);
    }
}
