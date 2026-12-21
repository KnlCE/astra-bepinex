// SPDX-License-Identifier: MIT
using System;
using Astra.Bridge;
using Xunit;

/// <summary>
/// <see cref="EffectsLaw"/>: what a game's image effects did to its picture, read from a copy before them and
/// one after, whatever else is in the picture: a copy upside down, her own box, a few pixels an effect drew
/// over, a black frame.
/// </summary>
public class EffectsLawTests
{
    const int W = 64, H = 36;

    /// <summary>A picture of many grey and coloured mid-tones that differ from row to row (so a copy upside
    /// down does not pair with itself).</summary>
    static float[] World()
    {
        var p = new float[W * H * 3];
        var rng = new Random(7);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = (y * W + x) * 3;
                float level = 0.05f + 0.6f * y / H + 0.2f * (float)rng.NextDouble();
                p[i] = level * (0.8f + 0.4f * (float)rng.NextDouble());
                p[i + 1] = level * (0.8f + 0.4f * (float)rng.NextDouble());
                p[i + 2] = level * (0.8f + 0.4f * (float)rng.NextDouble());
            }
        return p;
    }

    static float[] Graded(float[] world, float r, float g, float b)
    {
        var p = (float[])world.Clone();
        for (int i = 0; i < p.Length; i += 3)
        {
            p[i] *= r;
            p[i + 1] *= g;
            p[i + 2] *= b;
        }
        return p;
    }

    static float[] UpsideDown(float[] p)
    {
        var q = new float[p.Length];
        for (int y = 0; y < H; y++)
            Array.Copy(p, y * W * 3, q, (H - 1 - y) * W * 3, W * 3);
        return q;
    }

    [Fact]
    public void A_warm_brightening_grade_is_read_per_channel()
    {
        var before = World();
        var got = EffectsLaw.Measure(before, Graded(before, 1.4f, 1.2f, 0.9f), W, H, null);
        Assert.True(got.Ok, got.Why);
        Assert.Equal(1.4, got.R, 3);
        Assert.Equal(1.2, got.G, 3);
        Assert.Equal(0.9, got.B, 3);
        Assert.False(got.Flipped);
    }

    [Fact]
    public void A_copy_upside_down_is_paired_the_right_way()
    {
        var before = World();
        var got = EffectsLaw.Measure(before, UpsideDown(Graded(before, 1.3f, 1.3f, 1.3f)), W, H, null);
        Assert.True(got.Ok, got.Why);
        Assert.True(got.Flipped);
        Assert.Equal(1.3, got.R, 3);
        Assert.Equal(1.3, got.B, 3);
    }

    [Fact]
    public void Her_box_in_the_copy_after_does_not_move_the_reading()
    {
        var before = World();
        var after = Graded(before, 1.25f, 1.1f, 1f);
        // She is drawn into the copy after: a bright cut-out over a fifth of the picture.
        Func<int, int, bool> hers = (x, y) => x >= 20 && x < 36 && y >= 5 && y < 30;
        for (int y = 5; y < 30; y++)
            for (int x = 20; x < 36; x++)
            {
                int i = (y * W + x) * 3;
                after[i] = 0.95f;
                after[i + 1] = 0.8f;
                after[i + 2] = 0.75f;
            }
        var got = EffectsLaw.Measure(before, after, W, H, hers);
        Assert.True(got.Ok, got.Why);
        Assert.Equal(1.25, got.R, 3);
        Assert.Equal(1.1, got.G, 3);
        Assert.Equal(1.0, got.B, 3);
    }

    [Fact]
    public void Outlines_drawn_over_some_pixels_leave_the_median_where_it_was()
    {
        var before = World();
        var after = Graded(before, 1.2f, 1.2f, 1.2f);
        for (int i = 0; i < W * H; i += 7) // one pixel in seven, black
            after[i * 3] = after[i * 3 + 1] = after[i * 3 + 2] = 0f;
        var got = EffectsLaw.Measure(before, after, W, H, null);
        Assert.True(got.Ok, got.Why);
        Assert.InRange(got.R, 1.15, 1.25);
        Assert.InRange(got.G, 1.15, 1.25);
    }

    [Fact]
    public void A_black_copy_after_is_no_reading()
    {
        var got = EffectsLaw.Measure(World(), new float[W * H * 3], W, H, null);
        Assert.False(got.Ok);
    }

    [Fact]
    public void Unrelated_pictures_are_no_reading()
    {
        var before = World();
        var after = Graded(before, 1f, 1f, 1f);
        var rng = new Random(3);
        for (int i = 0; i < after.Length; i++) after[i] = (float)Math.Pow(10, rng.NextDouble() * 4 - 3); // 0.001..10
        var got = EffectsLaw.Measure(before, after, W, H, null);
        Assert.False(got.Ok);
    }

    [Fact]
    public void She_filling_the_view_is_no_reading()
    {
        var before = World();
        var got = EffectsLaw.Measure(before, Graded(before, 2f, 2f, 2f), W, H, (x, y) => true);
        Assert.False(got.Ok);
    }

    [Fact]
    public void A_gamma_project_s_gain_is_taken_to_linear_light_and_held_in_bounds()
    {
        Assert.Equal(1.3, EffectsLaw.LightGain(1.3, linearProject: true), 6);
        Assert.Equal(Math.Pow(1.3, 2.2), EffectsLaw.LightGain(1.3, linearProject: false), 6);
        Assert.Equal(EffectsLaw.MaxGain, EffectsLaw.LightGain(5, linearProject: true));
        Assert.Equal(EffectsLaw.MinGain, EffectsLaw.LightGain(0.1, linearProject: false));
        Assert.Equal(1.0, EffectsLaw.LightGain(0, linearProject: true));
    }

    [Fact]
    public void A_tonemappers_curve_over_the_mid_tones_is_still_one_reading()
    {
        var before = World();
        var after = (float[])before.Clone();
        for (int k = 0; k < after.Length; k++) after[k] = 1.6f * after[k] / (1f + after[k]); // Reinhard, lifted
        var got = EffectsLaw.Measure(before, after, W, H, null);
        Assert.True(got.Ok, got.Why);
        Assert.True(got.Spread < EffectsLaw.MaxSpread / 2, $"spread {got.Spread}");
    }

    [Fact]
    public void A_picture_the_effects_changed_unevenly_gives_no_reading()
    {
        // a dark picture whose after-copy is noise about the before: one channel cut to 5-100 % at random
        var before = World();
        var after = (float[])before.Clone();
        var rng = new Random(3);
        for (int k = 0; k < after.Length; k++) after[k] *= 0.05f + 0.95f * (float)rng.NextDouble();
        var got = EffectsLaw.Measure(before, after, W, H, null);
        Assert.False(got.Ok);
        Assert.True(got.Spread > EffectsLaw.MaxSpread, $"spread {got.Spread}");
        Assert.Contains("unevenly", got.Why);
    }

    [Fact]
    public void A_grade_that_cuts_one_channel_moves_her_brightness_not_her_colours()
    {
        // red cut to a quarter (a night grade): her light darkens by the picture's brightness, its colour
        // stays within TintMax of neutral - pink hair never turns olive
        var g = EffectsLaw.LightGains(0.25, 1.0, 1.0, linearProject: true);
        double lum = 0.2126 * 0.25 + 0.7152 + 0.0722;
        double level = 0.2126 * g[0] + 0.7152 * g[1] + 0.0722 * g[2];
        Assert.InRange(level, lum * 0.97, lum * 1.03);
        for (int c = 0; c < 3; c++) Assert.InRange(g[c] / level, 1 - EffectsLaw.TintMax - 1e-9, 1 + EffectsLaw.TintMax + 1e-9);
        // a neutral grade is left as it is, a mild tint too
        Assert.All(EffectsLaw.LightGains(1.2, 1.2, 1.2, true), x => Assert.Equal(1.2, x, 9));
        var mild = EffectsLaw.LightGains(1.0, 1.0, 1.04, true);
        Assert.Equal(1.04 / (0.2126 + 0.7152 + 0.0722 * 1.04), mild[2] / (0.2126 * mild[0] + 0.7152 * mild[1] + 0.0722 * mild[2]), 6);
        // the brightness is held to MinGain..MaxGain as before
        Assert.All(EffectsLaw.LightGains(0.01, 0.01, 0.01, true), x => Assert.Equal(EffectsLaw.MinGain, x, 9));
    }

    [Fact]
    public void The_last_three_readings_hold_one_jump_out()
    {
        var held = new LastThree();
        Assert.Equal(new double[3], held.Median());
        held.Add(1, 2, 3);
        Assert.Equal(new double[] { 1, 2, 3 }, held.Median());
        held.Add(3, 2, 1);
        Assert.Equal(new double[] { 2, 2, 2 }, held.Median());
        held.Add(1.1, 2.1, 3.1);
        Assert.Equal(new double[] { 1.1, 2, 3 }, held.Median());
        held.Add(-5, 9, 3); // one jump: the two before it still hold the middle
        Assert.Equal(new double[] { 1.1, 2.1, 3 }, held.Median());
        held.Clear();
        Assert.Equal(0, held.Count);
    }

    /// <summary>Another picture: mid-tones that go across it instead of down it.</summary>
    static float[] OtherWorld()
    {
        var p = new float[W * H * 3];
        var rng = new Random(11);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = (y * W + x) * 3;
                float level = 0.05f + 0.8f * x / W + 0.1f * (float)rng.NextDouble();
                p[i] = p[i + 1] = p[i + 2] = level;
            }
        return p;
    }

    [Fact]
    public void Unrelated_pictures_that_pass_the_unrelated_line_still_give_no_reading()
    {
        // the copies are different pictures, close enough in brightness to stay under Unrelated: the
        // spread of their ratios is what refuses them, so her light does not jump
        var got = EffectsLaw.Measure(World(), OtherWorld(), W, H, null);
        Assert.True(got.Apart < EffectsLaw.Unrelated, $"apart {got.Apart}");
        Assert.False(got.Ok);
        Assert.True(got.Spread > EffectsLaw.MaxSpread, $"spread {got.Spread}");
    }

    [Fact]
    public void A_strong_even_darkening_just_under_the_unrelated_line_is_a_reading_held_to_the_floor()
    {
        // one number over the whole picture (×0.31: a mean log difference of 1.17) is a real grade: read,
        // no spread, and her light goes no lower than MinGain
        var before = World();
        var got = EffectsLaw.Measure(before, Graded(before, 0.31f, 0.31f, 0.31f), W, H, null);
        Assert.True(got.Ok, got.Why);
        Assert.True(got.Apart > 1.1 && got.Apart < EffectsLaw.Unrelated, $"apart {got.Apart}");
        Assert.True(got.Spread < 0.01, $"spread {got.Spread}");
        Assert.All(EffectsLaw.LightGains(got.R, got.G, got.B, true), x => Assert.Equal(EffectsLaw.MinGain, x, 3));
    }

    [Fact]
    public void A_lone_reading_among_refusals_never_moves_her()
    {
        // refused, refused, a reading of ×0.31 that passed (just under Unrelated), refused: the effects on her
        // stay ×1 (log 0) - a refusal counts as what holds, so the lone pass is the minority
        var held = new LastThree();
        double dark = Math.Log(0.31);
        held.Hold();
        held.Hold();
        held.Add(dark, dark, dark);
        Assert.Equal(new double[3], held.Median());
        held.Hold();
        Assert.Equal(new double[3], held.Median());
        // what passes in two of the last three moves it
        held.Add(dark, dark, dark);
        held.Add(dark, dark, dark);
        Assert.All(held.Median(), x => Assert.Equal(dark, x, 9));
        // and a refusal never changes the median itself
        held.Add(0, 0, 0);
        var before = held.Median();
        held.Hold();
        Assert.Equal(before, held.Median());
    }

    [Fact]
    public void After_a_start_only_what_passes_twice_moves_her()
    {
        // a new scene or camera starts the effects' hold at neutral: the first reading to pass (×0.31, the
        // copies just under Unrelated) and a refusal leave her at ×1; two passes move her
        double dark = Math.Log(0.31);
        var held = new LastThree(neutral: true);
        Assert.Equal(3, held.Count);
        held.Add(dark, dark, dark);
        held.Hold();
        Assert.Equal(new double[3], held.Median());
        held.Neutral();
        held.Add(dark, dark, dark);
        held.Add(dark, dark, dark);
        Assert.All(held.Median(), x => Assert.Equal(dark, x, 9));
    }
}
