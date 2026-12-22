// SPDX-License-Identifier: MIT
using System;

namespace Astra.Bridge
{
    /// <summary>What she takes up when a stroll is due.</summary>
    internal enum Pastime
    {
        Stroll,
        /// <summary>She sits down: by a wall or on open floor near them, where there is room.</summary>
        Rest,
        /// <summary>Something of her own where she stands.</summary>
        Play,
    }

    /// <summary>
    /// How she passes the time while the player is away from the keyboard: they stand, and their view with them.
    /// Now and then, instead of a stroll, she sits down, or does something of her own. What a rest LOOKS like is her
    /// animation set's (the tokens below, <c>rest_*</c>); here is when, how long, and where from a wall. Only to an
    /// engine that names <see cref="Cap"/>.
    /// </summary>
    internal sealed class RestLaw
    {
        internal const string Cap = "rest";
        internal const string Floor = "rest_floor", Wall = "rest_wall", Lean = "rest_lean", Play = "rest_play", End = "rest_end";

        /// <summary>Away once they have stood this long, seconds, their view within <see cref="Turned"/> degrees.</summary>
        internal const float After = 45f, Turned = 5f;
        /// <summary>Each time a stroll is due: she sits down instead, or does something of her own.</summary>
        internal const double RestChance = 0.12, PlayChance = 0.18;
        /// <summary>By a wall she can lean on standing, she does rather than sit, this often.</summary>
        internal const double LeanChance = 0.4;
        /// <summary>Seconds between two rests at least; a rest's length.</summary>
        internal const float Every = 45f, Shortest = 45f, Longest = 130f;
        /// <summary>How long she stands for something of her own (the longest, a song).</summary>
        internal const float PlayFor = 20f;
        /// <summary>She has stood this long before she sits: told so while she still walks up to her spot, her set
        /// would not take it (its rests begin from standing).</summary>
        internal const float Still = 0.5f;
        /// <summary>She gets up this long before she walks (they run off: at once).</summary>
        internal const float GetUp = 2.2f;
        /// <summary>From a wall, her feet: her set's wall poses have her back this far behind them, units at her
        /// authored size.</summary>
        internal const float WallBack = 0.36f;
        /// <summary>A wall this near her is one to rest at; no less flat than this over her back (a shelf, a railing,
        /// a trunk are none).</summary>
        internal const float WallWithin = 9f, WallFlat = 0.06f;
        /// <summary>By a wall rather than out on the floor, this often, when there is room for both.</summary>
        internal const double WallChance = 0.65;
        /// <summary>The farthest from the player she sits down.</summary>
        internal const float Far = 10f;

        /// <summary>How far from the player she may be before she comes back, them standing: her strolls'
        /// <paramref name="leash"/>, or, on her way to a rest and in it, where rests are.</summary>
        internal static float Leash(float leash, bool resting) => resting ? Math.Max(leash, Far + 1f) : leash;

        /// <summary>Which of the fit places she takes, by a <paramref name="roll"/> of 0..1: any of them, a near one
        /// more often (each weighs 1 / (2 + its distance)). -1: there is none.</summary>
        internal static int Take(System.Collections.Generic.IReadOnlyList<float> distances, double roll)
        {
            double all = 0;
            foreach (float d in distances) all += 1 / (2.0 + d);
            double left = roll * all;
            for (int i = 0; i < distances.Count; i++)
                if ((left -= 1 / (2.0 + distances[i])) < 0) return i;
            return distances.Count - 1;
        }

        float awayFor, yaw, again;
        bool haveYaw;

        /// <summary>How long they have been away.</summary>
        internal float AwayFor => awayFor;

        /// <summary>One frame: whether they <paramref name="stand"/>, and their view's bearing, degrees.</summary>
        internal void Step(float dt, bool stand, float view)
        {
            again = Math.Max(0, again - dt);
            if (!stand || !haveYaw || Math.Abs(Off(view, yaw)) > Turned || float.IsNaN(view))
            {
                awayFor = 0;
                yaw = view;
                haveYaw = !float.IsNaN(view);
            }
            else awayFor += dt;
        }

        /// <summary>A stroll is due: what she takes up, by a <paramref name="roll"/> of 0..1.</summary>
        internal Pastime Pick(double roll)
        {
            if (awayFor < After) return Pastime.Stroll;
            if (roll < RestChance) return again > 0 ? Pastime.Stroll : Pastime.Rest;
            return roll < RestChance + PlayChance ? Pastime.Play : Pastime.Stroll;
        }

        /// <summary>A rest begins.</summary>
        internal void Began() => again = Every;

        static float Off(float a, float b)
        {
            float d = (a - b) % 360f;
            return d > 180f ? d - 360f : d < -180f ? d + 360f : d;
        }
    }
}
