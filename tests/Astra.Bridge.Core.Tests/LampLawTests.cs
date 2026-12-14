// SPDX-License-Identifier: MIT
using System;
using Astra.Bridge;
using Xunit;

/// <summary>
/// <see cref="LampLaw"/>: the engine's lamp law over all of her agrees with the pipeline's, for a lamp that fades
/// to zero at its range and for one with the plain inverse square up to a hard cut, near the range too.
/// </summary>
public class LampLawTests
{
    // A plain inverse square to a hard cut at the range (HDRP with range attenuation off).
    static float HardCut(float d, float range) => d < range ? 1f / Math.Max(d * d, 1e-4f) : 0f;

    // The inverse square faded to zero at the range (URP, HDRP's usual): the engine's own.
    static float Fades(float d, float range) => LampLaw.Window(d, range) / Math.Max(d * d, 1e-4f);

    [Theory]
    [InlineData(10f, 9.9f)]
    [InlineData(10f, 5f)]
    [InlineData(10f, 1f)]
    [InlineData(3f, 2.8f)]
    public void A_hard_cut_lamp_lights_all_of_her_as_its_pipeline_does(float range, float chest)
    {
        float sent = LampLaw.SentRange(range, fades: false);
        float intensity = LampLaw.Intensity(HardCut(chest, range), chest, sent);
        Assert.True(intensity > 0);
        // At her chest, exactly.
        Assert.Equal(HardCut(chest, range), LampLaw.Engine(intensity, chest, sent), 3);
        // Her head 0.4 m nearer the lamp and her feet 0.4 m farther (still inside its range): within 15 %.
        foreach (float d in new[] { chest - 0.4f, Math.Min(chest + 0.4f, range - 0.01f) })
        {
            float ratio = LampLaw.Engine(intensity, d, sent) / HardCut(d, range);
            Assert.InRange(ratio, 0.85f, 1.15f);
        }
    }

    [Fact]
    public void Sent_with_its_own_range_a_hard_cut_lamp_was_many_times_too_bright_on_her_near_side()
    {
        // What the engine made of it before: the window over its own range set to match at her chest.
        const float range = 10f, chest = 9.9f;
        float intensity = LampLaw.Intensity(HardCut(chest, range), chest, range);
        float ratio = LampLaw.Engine(intensity, chest - 0.4f, range) / HardCut(chest - 0.4f, range);
        Assert.True(ratio > 10f, $"near side {ratio:0.0}x");
    }

    [Theory]
    [InlineData(10f, 9.9f)]
    [InlineData(10f, 4f)]
    public void A_lamp_that_fades_at_its_range_is_sent_its_own_and_matches_everywhere(float range, float chest)
    {
        float sent = LampLaw.SentRange(range, fades: true);
        Assert.Equal(range, sent);
        float intensity = LampLaw.Intensity(Fades(chest, range), chest, sent);
        for (float d = 0.5f; d < range; d += 0.37f)
            Assert.Equal(Fades(d, range), LampLaw.Engine(intensity, d, sent), 4);
    }

    [Fact]
    public void Nothing_is_sent_where_the_window_has_closed()
    {
        Assert.Equal(0f, LampLaw.Intensity(1f, 10f, 10f));
        Assert.Equal(0f, LampLaw.Window(12f, 10f));
        Assert.Equal(0f, LampLaw.Window(1f, 0f));
        Assert.Equal(1f, LampLaw.Window(0f, 10f));
    }
}
