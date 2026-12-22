// SPDX-License-Identifier: MIT
using System;
using Astra.Bridge;
using Xunit;

/// <summary>
/// <see cref="RestLaw"/>: she sits down or does something of her own only while the player is away, now and then,
/// and not two rests on end.
/// </summary>
public class RestLawTests
{
    static RestLaw Away(float seconds, float view = 90)
    {
        var r = new RestLaw();
        for (float t = 0; t < seconds; t += 0.1f) r.Step(0.1f, true, view);
        return r;
    }

    [Fact]
    public void Only_strolls_until_they_have_been_away_a_while()
    {
        var r = Away(RestLaw.After - 2);
        for (double roll = 0; roll < 1; roll += 0.05) Assert.Equal(Pastime.Stroll, r.Pick(roll));
        r = Away(RestLaw.After + 2);
        Assert.Equal(Pastime.Rest, r.Pick(0));
        Assert.Equal(Pastime.Play, r.Pick(RestLaw.RestChance + 0.01));
        Assert.Equal(Pastime.Stroll, r.Pick(RestLaw.RestChance + RestLaw.PlayChance + 0.01));
        Assert.True(RestLaw.RestChance + RestLaw.PlayChance < 0.5, "most of the time she strolls");
    }

    [Fact]
    public void A_step_or_a_look_about_says_they_are_here()
    {
        var r = Away(RestLaw.After + 2);
        r.Step(0.1f, false, 90);
        Assert.Equal(Pastime.Stroll, r.Pick(0));
        r = Away(RestLaw.After + 2);
        r.Step(0.1f, true, 90 + RestLaw.Turned + 1);
        Assert.Equal(Pastime.Stroll, r.Pick(0));
        // A slow turn adds up: it is measured from where they last looked, not from frame to frame.
        r = new RestLaw();
        for (int i = 0; i < 2000; i++) r.Step(0.1f, true, i * 0.2f);
        Assert.Equal(Pastime.Stroll, r.Pick(0));
        // Across ±180 a hair's sway is none.
        r = new RestLaw();
        for (int i = 0; i < 600; i++) r.Step(0.1f, true, i % 2 == 0 ? 179.5f : -179.5f);
        Assert.Equal(Pastime.Rest, r.Pick(0));
    }

    [Fact]
    public void No_two_rests_on_end()
    {
        var r = Away(RestLaw.After + 2);
        r.Began();
        r.Step(0.1f, true, 90);
        Assert.Equal(Pastime.Stroll, r.Pick(0));
        Assert.Equal(Pastime.Play, r.Pick(RestLaw.RestChance + 0.01));
        for (float t = 0; t < RestLaw.Every; t += 0.1f) r.Step(0.1f, true, 90);
        Assert.Equal(Pastime.Rest, r.Pick(0));
    }

    [Fact]
    public void Any_fit_place_may_be_taken_a_near_one_more_often()
    {
        Assert.Equal(-1, RestLaw.Take(new float[0], 0.5));
        var took = new int[3];
        for (int i = 0; i < 1000; i++) took[RestLaw.Take(new[] { 8f, 1f, 4f }, i / 1000.0)]++;
        Assert.True(took[1] > took[2] && took[2] > took[0], string.Join(" ", took));
        Assert.True(took[0] > 100, "the far one is never taken");
        Assert.Equal(2, RestLaw.Take(new[] { 8f, 1f, 4f }, 1.0));
    }

    [Fact]
    public void A_place_farther_than_her_strolls_does_not_call_her_back()
    {
        Assert.True(RestLaw.Leash(6, true) > RestLaw.Far);
        Assert.Equal(6, RestLaw.Leash(6, false));
        Assert.Equal(20, RestLaw.Leash(20, true));
    }
}
