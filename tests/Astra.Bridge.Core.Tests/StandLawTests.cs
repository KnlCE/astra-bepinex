// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using Astra.Bridge;
using Xunit;

/// <summary>
/// <see cref="StandLaw"/>: standing about, she turns to you past a threshold and all the way round, and a stroll
/// due just after such a turn waits until she has looked at you a moment, so that the turn to you and the stroll
/// off are never one long spin.
/// </summary>
public class StandLawTests
{
    const float Dt = 1f / 60;
    const float Deg = (float)(Math.PI / 180);
    const float SetOff = 0.05f, StrollPace = 1.5f;

    /// <summary>Her stand played through frame by frame as the stock follower plays it (Follower.Step: its Idle,
    /// then her gait, then her facing): you stand <paramref name="youAt"/> radians off her facing; a stroll is due
    /// in <paramref name="strollDueIn"/> seconds toward <paramref name="strollTo"/>, waiting by StandLaw.StrollWait
    /// unless <paramref name="wait"/> is off (the follower before it); she sets off from the way she faces by her
    /// gait (GaitLaw.Step: on the spot first) and faces where it heads; standing, she turns to you by
    /// StandLaw.Turning, 3.5 rad/s near you and 4.7 farther. Each frame's turn of her facing, radians, signed.</summary>
    static (List<float> turns, float setOffAt, float heading) PlayStand(float youAt, bool near, float strollDueIn,
        float strollTo, float seconds = 4f, bool wait = true)
    {
        var turns = new List<float>();
        float facing = 0, heading = 0, speed = 0, change = 0, sinceTurned = 99, idleLeft = strollDueIn, setOffAt = -1;
        bool turning = false, strolling = false;
        for (int i = 1; i <= seconds / Dt; i++)
        {
            if (!strolling && (idleLeft -= Dt) <= 0)
            {
                float w = wait ? StandLaw.StrollWait(sinceTurned) : 0;
                if (w > 0) idleLeft = w;
                else
                {
                    strolling = true;
                    setOffAt = i * Dt;
                }
            }
            float wantX = strolling ? (float)Math.Cos(strollTo) * StrollPace : 0;
            float wantZ = strolling ? (float)Math.Sin(strollTo) * StrollPace : 0;
            float wantFlat = strolling ? StrollPace : 0;
            if (speed < 0.05f && wantFlat <= SetOff) heading = facing;
            GaitLaw.Step(ref heading, ref speed, ref change, wantX, wantZ, Dt);
            bool settingOff = speed <= 0.3f && wantFlat > SetOff;
            float face = speed > 0.3f || settingOff ? heading : youAt;
            float off = GaitLaw.Wrap(face - facing);
            if (speed > 0.3f || settingOff) turning = false;
            else turning = StandLaw.Turning(turning, Math.Abs(off) / Deg, near, lookingAround: false);
            sinceTurned = turning ? 0 : sinceTurned + Dt;
            float turn = 0;
            if (speed > 0.3f || settingOff || turning)
            {
                float rate = (near ? 3.5f : 4.7f) * Dt;
                turn = Math.Clamp(off, -rate, rate);
                facing += turn;
            }
            turns.Add(turn);
        }
        return (turns, setOffAt, heading);
    }

    /// <summary>Her longest turn one way round, degrees: frames turning the same way, a stand of under
    /// <paramref name="still"/> seconds within it (a turn to you and a stroll off the moment after are one spin to
    /// the eye).</summary>
    static float LongestOneWay(List<float> turns, float still = 0.5f)
    {
        float longest = 0, run = 0;
        int sign = 0, stood = 0;
        foreach (float t in turns)
        {
            if (Math.Abs(t) < 1e-6f)
            {
                if (++stood * Dt >= still) run = sign = 0;
                continue;
            }
            stood = 0;
            int s = Math.Sign(t);
            if (s != sign) run = 0;
            sign = s;
            run += Math.Abs(t);
            longest = Math.Max(longest, run);
        }
        return longest / Deg;
    }

    [Theory]
    [InlineData(100f, 250f, false)] // you to her right, a stroll behind her on the same side: 100° + 150°
    [InlineData(150f, 300f, false)] // 150° + 150°: the 300° the engine's port showed
    [InlineData(140f, 290f, true)] // near you, turning slower
    [InlineData(-120f, -280f, false)] // to her left
    public void A_stroll_due_just_after_she_turns_to_you_waits_so_the_two_are_no_one_long_spin(float you, float stroll, bool near)
    {
        // The follower before it: the stroll set off the same way round from where her turn to you left her.
        var before = PlayStand(you * Deg, near, strollDueIn: 0.6f, strollTo: stroll * Deg, wait: false);
        Assert.True(LongestOneWay(before.turns) > 220, $"no long spin to begin with: {LongestOneWay(before.turns):0}°");

        var now = PlayStand(you * Deg, near, strollDueIn: 0.6f, strollTo: stroll * Deg);
        float spin = LongestOneWay(now.turns);
        TestContext.Current.TestOutputHelper?.WriteLine($"you {you}°, stroll {stroll}°, near {near}: one way {LongestOneWay(before.turns):0}° before, {spin:0}° now; set off at {before.setOffAt:0.00} s before, {now.setOffAt:0.00} s now");
        Assert.True(spin <= 180, $"turned {spin:0}° one way without standing between");
        // ...and she still turned to you, and still strolled off the way she meant, later.
        Assert.InRange(LongestOneWay(now.turns.GetRange(0, (int)(0.6f / Dt))), 0.5f * Math.Abs(you), 180);
        Assert.True(now.setOffAt > before.setOffAt, "the stroll did not wait");
        Assert.True(Math.Abs(GaitLaw.Wrap(now.heading - stroll * Deg)) < 2 * Deg, $"strolled off {now.heading / Deg:0}°, meant {stroll}°");
    }

    [Fact]
    public void A_stroll_while_she_faces_you_goes_when_due()
    {
        // You within her threshold: she never turns to you, and the stroll waits for nothing.
        var stand = PlayStand(10f * Deg, near: false, strollDueIn: 0.8f, strollTo: -60f * Deg, seconds: 3f);
        Assert.InRange(stand.setOffAt, 0.8f - Dt, 0.8f + 2 * Dt); // a frame of float rounding
    }

    [Fact]
    public void She_turns_to_you_past_the_threshold_and_all_the_way_round()
    {
        Assert.True(StandLaw.Turning(false, 20, near: true, lookingAround: false));
        Assert.False(StandLaw.Turning(false, 20, near: false, lookingAround: false)); // farther off: a little off is no turn
        Assert.True(StandLaw.Turning(false, 40, near: false, lookingAround: false));
        Assert.False(StandLaw.Turning(false, 90, near: true, lookingAround: true)); // looking around after a stroll
        Assert.True(StandLaw.Turning(true, 5, near: true, lookingAround: false)); // all the way round...
        Assert.False(StandLaw.Turning(true, 2, near: true, lookingAround: false)); // ...to under 3°
        Assert.True(StandLaw.Turning(true, float.NaN, near: true, lookingAround: false)); // no number keeps what she does
        Assert.False(StandLaw.Turning(false, float.NaN, near: true, lookingAround: false));
    }

    [Fact]
    public void A_stroll_waits_only_just_after_a_turn_and_never_for_long()
    {
        Assert.Equal(0, StandLaw.StrollWait(99));
        Assert.Equal(0, StandLaw.StrollWait(StandLaw.LookBeforeStroll));
        Assert.Equal(StandLaw.LookBeforeStroll, StandLaw.StrollWait(0), 4);
        Assert.InRange(StandLaw.StrollWait(0.5f), 0.01f, StandLaw.LookBeforeStroll);
        Assert.Equal(0, StandLaw.StrollWait(float.NaN));
        Assert.Equal(0, StandLaw.StrollWait(-1));
    }

    [Fact]
    public void A_strolls_way_goes_round_your_personal_space_never_through_it()
    {
        const float keep = 1.6f;
        // You at the origin, she 2.5 off on one side, the spot 2.5 off on the other: straight through you.
        float through = StandLaw.Nearest(-2.5f, 0, 2.5f, 0.3f, 0, 0);
        Assert.True(through < 0.5f, $"{through}");
        Assert.False(StandLaw.StrollKeepsClear(through, 2.5f, keep));
        // Round you, by a corner off to your side.
        float round = Math.Min(StandLaw.Nearest(-2.6f, 0, 0, 2.6f, 0, 0), StandLaw.Nearest(0, 2.6f, 2.6f, 0, 0, 0));
        Assert.True(StandLaw.StrollKeepsClear(round, 2.6f, keep), $"{round}");
        // Standing inside that clearance (1.7 off): off away from you, yes; nearer you, no.
        Assert.True(StandLaw.StrollKeepsClear(StandLaw.Nearest(1.7f, 0, 4f, 1f, 0, 0), 1.7f, keep));
        Assert.False(StandLaw.StrollKeepsClear(StandLaw.Nearest(1.7f, 0, -1f, 3f, 0, 0), 1.7f, keep));
        Assert.False(StandLaw.StrollKeepsClear(float.NaN, 2.5f, keep));
    }
}
