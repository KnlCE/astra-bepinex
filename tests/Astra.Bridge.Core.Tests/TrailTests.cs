// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using Astra.Bridge;
using Xunit;

/// <summary>
/// <see cref="Trail"/>: round a wall she goes the way the player went. Walls are segments here, what she can walk
/// straight to is what no wall crosses.
/// </summary>
public class TrailTests
{
    sealed class World
    {
        internal readonly List<(float ax, float az, float bx, float bz)> Walls = new();
        internal readonly Trail Trail = new();
        internal float X, Z;
        internal int Looks, MostLooks;

        internal bool Clear(float ax, float az, float bx, float bz)
        {
            foreach (var w in Walls)
            {
                float Side(float px, float pz, float qx, float qz, float rx, float rz) => (qx - px) * (rz - pz) - (qz - pz) * (rx - px);
                if (Side(ax, az, bx, bz, w.ax, w.az) * Side(ax, az, bx, bz, w.bx, w.bz) < 0
                    && Side(w.ax, w.az, w.bx, w.bz, ax, az) * Side(w.ax, w.az, w.bx, w.bz, bx, bz) < 0) return false;
            }
            return true;
        }

        internal void Walk(params (float x, float z)[] way)
        {
            var at = way[0];
            Trail.Note(at.x, 0, at.z);
            for (int i = 1; i < way.Length; i++)
            {
                float d = MathF.Sqrt((way[i].x - at.x) * (way[i].x - at.x) + (way[i].z - at.z) * (way[i].z - at.z));
                for (float s = 0.05f; s <= d; s += 0.05f)
                    Trail.Note(at.x + (way[i].x - at.x) * s / d, 0, at.z + (way[i].z - at.z) * s / d);
                at = way[i];
            }
        }

        internal int Reach()
        {
            Looks = 0;
            int k = Trail.Reach(X, Z, i =>
            {
                Looks++;
                Trail.At(i, out float x, out _, out float z);
                return Clear(X, Z, x, z);
            });
            MostLooks = Math.Max(MostLooks, Looks);
            return k;
        }

        /// <summary>She walks to the crumb she is given, a step at a time, looking again every few steps, until she
        /// sees (<paramref name="px"/>, <paramref name="pz"/>); false when she never does.</summary>
        internal bool Follow(float px, float pz)
        {
            for (int look = 0; look < 400; look++)
            {
                if (Clear(X, Z, px, pz)) return true;
                int k = Reach();
                if (k < 0) return false;
                Trail.At(k, out float x, out _, out float z);
                for (int i = 0; i < 4; i++)
                {
                    float d = MathF.Sqrt((x - X) * (x - X) + (z - Z) * (z - Z));
                    if (d < 0.1f) break;
                    float nx = X + (x - X) / d * 0.1f, nz = Z + (z - Z) / d * 0.1f;
                    Assert.True(Clear(X, Z, nx, nz), "never through a wall");
                    X = nx;
                    Z = nz;
                }
            }
            return false;
        }
    }

    static World Room()
    {
        // A room 10 by 8, its door in the far wall; she stands inside, they went out and back along the outside.
        var w = new World { X = -3, Z = -1 };
        w.Walls.Add((-5, -4, -5, 4));
        w.Walls.Add((-5, -4, 5, -4));
        w.Walls.Add((-5, 4, 5, 4));
        w.Walls.Add((5, -4, 5, 1));
        w.Walls.Add((5, 2.2f, 5, 4));
        w.Walk((-3, 0), (3, 1.6f), (6, 1.6f), (6.2f, 5.2f), (-3, 5.4f));
        return w;
    }

    [Fact]
    public void Round_a_wall_she_goes_the_way_they_went()
    {
        var w = Room();
        Assert.False(w.Clear(w.X, w.Z, -3, 5.4f));
        Assert.True(w.Follow(-3, 5.4f), $"she comes out by the door (at {w.X:0.0} {w.Z:0.0})");
        Assert.True(w.Z > 4 || w.X > 5, "she is out of the room");
        Assert.InRange(w.MostLooks, 1, Trail.Looks + Trail.Halvings + 5);
    }

    [Fact]
    public void Where_they_went_as_she_cannot_there_is_no_way_rather_than_one_back_and_forth()
    {
        var w = new World { X = -3, Z = 0 };
        w.Walls.Add((0, -100, 0, 100));
        w.Walk((-4, 0), (4, 0)); // over the wall
        Assert.False(w.Follow(4, 0));
        Assert.InRange(w.X, -1f, 0f);
    }

    [Fact]
    public void A_jump_of_theirs_starts_the_trail_over_and_it_keeps_only_so_much()
    {
        var t = new Trail();
        for (float x = 0; x < 100; x += 0.1f) t.Note(x, 0, 0);
        Assert.InRange(t.Count, Trail.Most - 1, Trail.Most);
        t.At(t.Count - 1, out float last, out _, out _);
        Assert.InRange(last, 98.5f, 100f);
        t.Note(300, 0, 0);
        Assert.Equal(1, t.Count);
        t.Note(300.1f, 0, 0);
        Assert.Equal(1, t.Count);
        Assert.Equal(-1, t.Reach(0, 0, _ => false));
        Assert.Equal(0, t.Reach(0, 0, _ => true));
    }

    [Fact]
    public void She_keeps_to_the_crumb_she_heads_for_when_a_look_passes_it_over()
    {
        var t = new Trail();
        for (float x = 0; x <= 40; x += 0.5f) t.Note(x, 0, 0);
        int first = t.Reach(-3, 0, i => i <= 37);
        Assert.InRange(first, 30, 37);
        // The next look, a stride apart, meets only an old one: the one she is on her way to is still clear.
        int again = t.Reach(-2, 0, i => i == first || i <= 3);
        Assert.Equal(first, again);
        // ...and once it is not, she takes what there is.
        Assert.InRange(t.Reach(-2, 0, i => i <= 3), 0, 3);
    }
}
