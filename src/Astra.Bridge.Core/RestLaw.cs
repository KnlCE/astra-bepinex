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
        /// <summary>Something of her own: she comes up to the player's lens, or warms up where she stands.</summary>
        Own,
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
        internal const string Floor = "rest_floor", Lie = "rest_lie", Wall = "rest_wall", Lean = "rest_lean",
            Camera = "rest_camera", Play = "rest_play", End = "rest_end";

        /// <summary>Away once they have stood this long, seconds, their view within <see cref="Turned"/> degrees.</summary>
        internal const float After = 45f, Turned = 5f;
        /// <summary>Each time a stroll is due: she sits down instead, or does something of her own.</summary>
        internal const double RestChance = 0.12, OwnChance = 0.35;
        /// <summary>By a wall she can lean on standing, she does rather than sit, this often.</summary>
        internal const double LeanChance = 0.4;
        /// <summary>From one rest's beginning to the next, seconds, at least; a rest's length. What she seldom does is
        /// what is worth seeing: more often it soon grates.</summary>
        internal const float Every = 240f, Shortest = 45f, Longest = 130f;
        /// <summary>Something of her own: not before they have been away this long, and this long from one to the next
        /// (whether they were back meanwhile or not). The first comes early and the next one late: a game's own
        /// character soon takes something out or turns the view, and then there is no lens to come up to.</summary>
        internal const float OwnAfter = 60f, OwnEvery = 600f;
        /// <summary>It is a visit to their lens this often; else she warms up. No place before it, or no way there: she
        /// strolls on and tries again from elsewhere, for this long, before she warms up instead.</summary>
        internal const double CameraChance = 0.6;
        internal const float VisitWaits = 120f;
        /// <summary>How long she stands for the warm-up, and before their lens.</summary>
        internal const float PlayFor = 20.5f, VisitFor = 12f;
        /// <summary>On open floor she lies down rather than sits, this often, where there is room for it; so far to
        /// each side of her feet it takes, at her authored size.</summary>
        internal const double LieChance = 0.15;
        internal const float LieRoom = 0.75f;
        /// <summary>She has stood this long before she sits: told so while she still walks up to her spot, her set
        /// would not take it (its rests begin from standing).</summary>
        internal const float Still = 0.5f;
        /// <summary>She gets up this long before she walks (they run off: at once).</summary>
        internal const float GetUp = 2.2f, GetUpLying = 3.7f, LeaveLens = 0.6f;

        /// <summary>How long <paramref name="token"/>'s end takes her, before she walks.</summary>
        internal static float EndOf(string token) => token == Lie ? GetUpLying : token == Camera ? LeaveLens : GetUp;

        /// <summary>Before a lens she stands this far from it, at her authored size; a lens tilted more than this has no
        /// place before it; and her face has to come this high over her ground to be in its picture: from bending a
        /// little to it, to as far up as her set takes her.</summary>
        internal const float LensOff = 0.4f, LensTilt = 35f, LensLow = 1.1f, LensHigh = 2.1f;

        /// <summary>Whether a lens <paramref name="up"/> over her ground, looking <paramref name="pitch"/> degrees up
        /// (down: negative), sees her face when she stands before it.</summary>
        internal static bool LensFits(float up, float pitch, float scale)
        {
            if (!(Math.Abs(pitch) <= LensTilt)) return false;
            double at = up + Math.Tan(pitch * Math.PI / 180) * LensOff * scale;
            return at >= LensLow * scale && at <= LensHigh * scale;
        }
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

        float awayFor, yaw, again, own;
        float? visitSince; // she means to visit their lens: since they had been away this long
        bool haveYaw;

        /// <summary>How long they have been away.</summary>
        internal float AwayFor => awayFor;

        /// <summary>One frame: whether they <paramref name="stand"/>, and their view's bearing, degrees.</summary>
        internal void Step(float dt, bool stand, float view)
        {
            again = Math.Max(0, again - dt);
            own = Math.Max(0, own - dt);
            if (awayFor < After) visitSince = null;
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
            return roll < RestChance + OwnChance && awayFor >= OwnAfter && own <= 0 ? Pastime.Own : Pastime.Stroll;
        }

        /// <summary>A rest begins.</summary>
        internal void Began() => again = Every;

        /// <summary>Something of her own is due: whether it is a visit to their lens, by a <paramref name="roll"/> of
        /// 0..1. Once it is, it stays one while she finds no place there, <see cref="VisitWaits"/> long.</summary>
        internal bool Visits(double roll)
        {
            if (visitSince == null && roll < CameraChance) visitSince = awayFor;
            return visitSince != null && awayFor - visitSince.Value <= VisitWaits;
        }

        /// <summary>Something of her own begins.</summary>
        internal void BeganOwn()
        {
            own = OwnEvery;
            visitSince = null;
        }

        static float Off(float a, float b)
        {
            float d = (a - b) % 360f;
            return d > 180f ? d - 360f : d < -180f ? d + 360f : d;
        }
    }
}
