// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;

namespace Astra.Bridge
{
    /// <summary>
    /// What a game's image effects did to its own picture: two small copies of it, one taken before its
    /// effects and one after, matched pixel to pixel. Per channel, the median of after / before over the
    /// world's mid-tones is the answer; <see cref="LightGain"/> turns it into a multiplier for her light.
    /// <para>
    /// The copies need not agree on which row is the top: a blit from the back buffer and one from an
    /// intermediate texture may differ. So both pairings are tried and the closer one kept, and her box is
    /// left out at both places (the caller's <c>hers</c> answers for either). A median, not a mean: an
    /// effect that draws over a few pixels (outlines, a vignette's corners, bloom about a lamp) does not
    /// move it.
    /// </para>
    /// </summary>
    public static class EffectsLaw
    {
        /// <summary>Fewer usable pixels than this and there is no reading (she fills the view, or the
        /// picture is black).</summary>
        public const int MinPixels = 200;

        /// <summary>Mean |log luminance| difference between the copies above which they are taken for
        /// unrelated pictures (one of them unreadable, or an effect that moves the whole picture).</summary>
        public const double Unrelated = 1.2;

        /// <summary>The most the effects may brighten or darken her light, per channel.</summary>
        public const double MinGain = 0.35, MaxGain = 3;

        /// <summary>The widest spread (median absolute deviation of the log ratios, in any channel) of a
        /// reading: past it the effects did not change the picture by one number here (a dark picture's
        /// noise, an effect that draws its own light), and there is no reading. 0.4 is a ×1.5 spread; a
        /// tonemapper's curve over the mid-tones stays well inside it.</summary>
        public const double MaxSpread = 0.4;

        /// <summary>How far her light's colour may move from neutral, per channel, after its brightness is
        /// taken out (as <see cref="SurroundLaw.TintMax"/>): a grade that cuts one channel must not turn her
        /// colours into others.</summary>
        public const double TintMax = 0.15;

        /// <summary>The world's mid-tones, by luminance before the effects: her own range, neither the
        /// black of a shadow (noise) nor a lamp or the sky past white (a tonemapper's shoulder).</summary>
        const double DarkestMid = 0.01, BrightestMid = 1.5;

        public struct Reading
        {
            /// <summary>False when there is no reading: <see cref="Why"/> says why.</summary>
            public bool Ok;
            public string Why;
            /// <summary>What the effects multiplied each channel of the picture by, over its mid-tones.</summary>
            public double R, G, B;
            /// <summary>How many pixels it was read from.</summary>
            public int Pixels;
            /// <summary>The copies were paired with one of them upside down.</summary>
            public bool Flipped;
            /// <summary>The mean |log luminance| difference of the pairing kept.</summary>
            public double Apart;
            /// <summary>The widest channel's median absolute deviation of the log ratios.</summary>
            public double Spread;
        }

        static double Luma(float[] p, int i) => 0.2126 * p[i] + 0.7152 * p[i + 1] + 0.0722 * p[i + 2];

        // The pixels' log ratios, per channel, kept between readings: a reading every half second made
        // some 200 KB of garbage each time.
        [ThreadStatic] static List<double>[] scratch;

        /// <summary>Read what the effects did.</summary>
        /// <param name="before">The copy before the effects: <paramref name="w"/>×<paramref name="h"/> pixels,
        /// RGB, rows in order.</param>
        /// <param name="after">The copy after them, the same shape.</param>
        /// <param name="hers">Whether pixel (x, y) is in her box (either way up); null = she is not there.</param>
        public static Reading Measure(float[] before, float[] after, int w, int h, Func<int, int, bool> hers)
        {
            if (before == null || after == null || before.Length < w * h * 3 || after.Length < w * h * 3)
                return new Reading { Why = "no copies" };
            double straight = Distance(before, after, w, h, hers, false), flipped = Distance(before, after, w, h, hers, true);
            bool flip = flipped < straight;
            double apart = Math.Min(straight, flipped);
            if (double.IsPositiveInfinity(apart)) return new Reading { Why = "too little of the world to read" };
            if (apart > Unrelated) return new Reading { Why = $"the pictures before and after do not match (mean log difference {apart:0.##})", Apart = apart };
            var logs = scratch ??= new[] { new List<double>(w * h), new List<double>(w * h), new List<double>(w * h) };
            foreach (var l in logs) l.Clear();
            int pixels = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (hers != null && hers(x, y)) continue;
                    int i = (y * w + x) * 3, j = ((flip ? h - 1 - y : y) * w + x) * 3;
                    double lb = Luma(before, i);
                    if (lb < DarkestMid || lb > BrightestMid) continue;
                    pixels++;
                    for (int c = 0; c < 3; c++)
                        if (before[i + c] > 0.005f && after[j + c] >= 0f)
                            logs[c].Add(Math.Log(Math.Max(after[j + c], 1e-4) / before[i + c]));
                }
            if (pixels < MinPixels) return new Reading { Why = "too few mid-tones", Pixels = pixels };
            var got = new Reading { Pixels = pixels, Flipped = flip, Apart = apart };
            var m = new double[3];
            for (int c = 0; c < 3; c++)
            {
                var v = logs[c];
                if (v.Count < MinPixels) return new Reading { Why = "too few mid-tones in a channel", Pixels = pixels, Flipped = flip, Apart = apart };
                double mid = Median(v);
                m[c] = Math.Exp(mid);
                for (int i = 0; i < v.Count; i++) v[i] = Math.Abs(v[i] - mid);
                got.Spread = Math.Max(got.Spread, Median(v));
            }
            got.R = m[0];
            got.G = m[1];
            got.B = m[2];
            if (got.Spread > MaxSpread)
            {
                got.Why = $"the effects change the picture unevenly here (spread ×{Math.Exp(got.Spread):0.##})";
                return got;
            }
            got.Ok = true;
            return got;
        }

        /// <summary>Her light's multiplier per channel from what the effects did to the picture
        /// (<see cref="Reading.R"/>, G, B): each taken to linear light (<see cref="LightGain"/>'s way), its
        /// brightness held to <see cref="MinGain"/>..<see cref="MaxGain"/>, its colour held to
        /// <see cref="TintMax"/> of neutral per channel.</summary>
        public static double[] LightGains(double r, double g, double b, bool linearProject)
        {
            var raw = new double[3];
            var m = new[] { r, g, b };
            for (int c = 0; c < 3; c++)
            {
                double v = m[c] > 0 ? m[c] : 1;
                raw[c] = Math.Max(1e-4, linearProject ? v : Math.Pow(v, 2.2));
            }
            double lum = 0.2126 * raw[0] + 0.7152 * raw[1] + 0.0722 * raw[2];
            double level = Math.Max(MinGain, Math.Min(MaxGain, lum));
            double shift = 0;
            var t = new double[3];
            for (int c = 0; c < 3; c++)
            {
                t[c] = raw[c] / lum;
                shift = Math.Max(shift, Math.Abs(t[c] - 1));
            }
            double scale = shift > TintMax ? TintMax / shift : 1;
            var gain = new double[3];
            for (int c = 0; c < 3; c++)
                gain[c] = Math.Max(MinGain, Math.Min(MaxGain, level * (1 + (t[c] - 1) * scale)));
            return gain;
        }

        /// <summary>A channel's multiplier for her light, from what the effects did to the picture there:
        /// light is linear, a gamma project's picture is not (its values go as light^(1/2.2)). Held to
        /// <see cref="MinGain"/>..<see cref="MaxGain"/>; a channel with no reading (0) stays 1.</summary>
        public static double LightGain(double measured, bool linearProject)
        {
            double m = measured > 0 ? measured : 1;
            double g = linearProject ? m : Math.Pow(m, 2.2);
            return Math.Max(MinGain, Math.Min(MaxGain, g));
        }

        /// <summary>The mean |log luminance| difference of the copies with the second one the same way up
        /// or flipped; +∞ when too few pixels count.</summary>
        static double Distance(float[] b, float[] a, int w, int h, Func<int, int, bool> hers, bool flip)
        {
            double sum = 0;
            int n = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (hers != null && hers(x, y)) continue;
                    int i = (y * w + x) * 3, j = ((flip ? h - 1 - y : y) * w + x) * 3;
                    double lb = Luma(b, i), la = Luma(a, j);
                    if (lb < DarkestMid || la < 0.002) continue;
                    sum += Math.Abs(Math.Log(la / lb));
                    n++;
                }
            return n < MinPixels ? double.PositiveInfinity : sum / n;
        }

        static double Median(List<double> v)
        {
            if (v.Count == 0) return 0;
            v.Sort();
            int n = v.Count;
            return n % 2 == 1 ? v[n / 2] : 0.5 * (v[n / 2 - 1] + v[n / 2]);
        }
    }
}
