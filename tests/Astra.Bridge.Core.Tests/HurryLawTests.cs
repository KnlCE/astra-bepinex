// SPDX-License-Identifier: MIT
using System;
using Astra.Bridge;
using Xunit;

/// <summary>Her top speed (<see cref="GaitLaw.Top"/>) is one for the process: the tests that set it run by
/// themselves, after the others, which read it.</summary>
[CollectionDefinition("sets her top speed", DisableParallelization = true)]
public class SetsHerTopSpeed { }

[Collection("sets her top speed")]
public class HurryLawTests
{
    const float Dt = 1 / 60f, Start = 4, Far = 30;

    /// <summary>She runs after a player going <paramref name="pace"/> along x from <paramref name="apart"/> ahead,
    /// her speed by her gait. Stops when she is put beside them (Far) or has come up to them.</summary>
    static (float mostSteps, float hardest, float apart, float seconds) Chase(float size, float pace, float apart, float seconds)
    {
        var hurry = new HurryLaw();
        float run = GaitLaw.RunTop * GaitLaw.PaceAt(size), her = 0, you = apart;
        float heading = 0, speed = 0, change = 0, was = 0, most = 0, hardest = 0, t = 0;
        float top = GaitLaw.Top;
        try
        {
            for (; t < seconds; t += Dt)
            {
                you += pace * Dt;
                if (you - her > Far || you - her < Start) break;
                GaitLaw.Top = run * hurry.Step(size, you, 0, you - her, run, Start, Far, Dt);
                GaitLaw.Step(ref heading, ref speed, ref change, 10, 0, Dt);
                her += speed * Dt;
                most = Math.Max(most, speed / size / GaitLaw.RunTop);
                hardest = Math.Max(hardest, Math.Abs(speed - was) / Dt);
                was = speed;
            }
        }
        finally { GaitLaw.Top = top; }
        return (most, hardest, you - her, t);
    }

    [Fact]
    public void After_a_player_she_cannot_catch_a_small_her_keeps_her_own_pace()
    {
        // A player runs about 5 units/s, she at half her size 2: hurrying (3) would only patter behind them.
        var (steps, _, apart, _) = Chase(0.5f, 5, 5, 60);
        Assert.True(steps < 1.02f, $"her legs went {steps} times as often as at her run");
        Assert.True(apart > Far, $"never put beside them: {apart} off");
    }

    [Fact]
    public void After_a_player_who_walks_or_stands_she_hurries_and_gets_there()
    {
        foreach (float pace in new[] { 0f, 1.5f, 2.2f })
        {
            var (steps, _, apart, t) = Chase(0.5f, pace, 25, 60);
            Assert.True(apart <= Start + 0.1f, $"at {pace}: still {apart} off after {t} s");
            Assert.True(steps > 1.3f && steps <= HurryLaw.Most + 0.01f, $"at {pace}: {steps}");
        }
    }

    [Fact]
    public void Her_speed_never_changes_harder_than_her_gait_allows_and_the_hurry_eases()
    {
        var (_, hardest, _, _) = Chase(0.5f, 1.5f, 25, 60);
        Assert.True(hardest <= GaitLaw.Brake + 0.01f, $"{hardest} units/s2");
        // The player starts and stops running, ten times over: it never steps.
        var hurry = new HurryLaw();
        float you = 20, was = 1;
        for (int i = 0; i < 1200; i++)
        {
            you += (i / 60 % 2 == 0 ? 5f : 0f) * Dt;
            float now = hurry.Step(0.5f, you, 0, 20, 2, Start, Far, Dt);
            Assert.True(Math.Abs(now - was) <= HurryLaw.Eases * Dt + 1e-5f, $"from {was} to {now}");
            was = now;
        }
    }

    [Fact]
    public void At_100_percent_her_speed_after_a_player_is_what_it_was_before_there_was_a_size()
    {
        // The same chase with and without the size's own multiplications: frame by frame the same speed.
        float top = GaitLaw.Top;
        try
        {
            foreach (float scale in new[] { 0.8f, 1f, 1.3f })
            {
                var hurry = new HurryLaw();
                float you = 25, h1 = 0, s1 = 0, c1 = 0, h2 = 0, s2 = 0, c2 = 0, her = 0;
                for (int i = 0; i < 1800; i++)
                {
                    you += (i / 300 % 2 == 0 ? 5f : 0f) * Dt;
                    float run = GaitLaw.TopFor(scale * GaitLaw.PaceAt(1), 7);
                    run *= hurry.Step(1, you, 0, you - her, run, Start, Far, Dt);
                    GaitLaw.Top = GaitLaw.TopFor(run / GaitLaw.RunTop, 7);
                    GaitLaw.Step(ref h1, ref s1, ref c1, 10, 0, Dt);
                    GaitLaw.Top = GaitLaw.TopFor(scale, 7);
                    GaitLaw.Step(ref h2, ref s2, ref c2, 10, 0, Dt);
                    Assert.Equal(s2, s1, 4);
                    her += s1 * Dt;
                }
            }
        }
        finally { GaitLaw.Top = top; }
    }

    [Fact]
    public void The_engine_can_step_to_every_speed_of_hers_without_a_slide()
    {
        // Its walk and run play at her speed over her size, a run of 3 at up to twice its tempo: past 6 of her own
        // metres a second its feet would slide. (astra-companion: the built-in set's states.move.)
        const float slides = 3f * 2;
        for (float size = 0.5f; size <= 2.001f; size += 0.05f)
        {
            float most = size < 1 ? Math.Min(HurryLaw.Most, 1 / size) : 1;
            Assert.True(GaitLaw.RunTop * GaitLaw.PaceAt(size) * most / size <= slides + 0.001f, $"at {size}");
        }
    }

    [Fact]
    public void At_her_full_size_or_bigger_or_near_you_nothing_changes()
    {
        foreach (var (size, apart) in new[] { (1f, 29f), (2f, 29f), (float.NaN, 29f), (0.5f, 6f), (0.5f, float.NaN) })
        {
            var hurry = new HurryLaw();
            for (int i = 0; i < 300; i++) Assert.Equal(1f, hurry.Step(size, 0, 0, apart, 2, Start, Far, Dt), 4);
        }
        // Come back to them, she is at her own pace again.
        var back = new HurryLaw();
        for (int i = 0; i < 300; i++) back.Step(0.5f, 0, 0, 20, 2, Start, Far, Dt);
        Assert.Equal(HurryLaw.Most, back.Now, 4);
        for (int i = 0; i < 300; i++) back.Step(0.5f, 0, 0, 3, 2, Start, Far, Dt);
        Assert.Equal(1f, back.Now, 4);
        // Never past the run she has at 100 %.
        for (float size = 0.5f; size < 1; size += 0.05f)
        {
            var hurry = new HurryLaw();
            float now = 1;
            for (int i = 0; i < 600; i++) now = hurry.Step(size, 0, 0, 29, GaitLaw.RunTop * size, Start, Far, Dt);
            Assert.True(size * now <= 1.0001f, $"at {size}: {now}");
        }
    }
}
