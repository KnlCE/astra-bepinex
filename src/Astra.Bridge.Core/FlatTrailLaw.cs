// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;

namespace Astra.Bridge
{
    /// <summary>
    /// How she follows in a 2D game: the way the player went, jumps, falls and ladders with it, some way behind.
    /// Nothing of the level is asked: where they passed, she can. The way is kept as steps, each with the time it
    /// took them, and she plays them at their own pace, so a jump of hers is the arc theirs was.
    /// <list type="bullet">
    /// <item>She stops only where they stood, and starts a jump only once they have landed from it and gone on: she
    /// never hangs in the air waiting, nor lands on them.</item>
    /// <item>Where they come back over their own way it is wound up, so she neither walks a detour they have
    /// undone nor copies a jump on the spot.</item>
    /// <item>A jump of theirs no legs make (a door, a load, a teleport) starts the way over, and she is put
    /// beside them.</item>
    /// </list>
    /// Lengths are in player heights (a 2D game's units are any size), the caller's distances in units. The same
    /// for a view from the side and from above, where they are always on the ground. Pure.
    /// </summary>
    internal sealed class FlatTrail
    {
        /// <summary>A step is kept every this many heights.</summary>
        internal const float Every = 0.15f;
        /// <summary>Further than this in one frame is a teleport of theirs, heights.</summary>
        internal const float Jump = 4f;
        /// <summary>Back this near a place they stood, the way since is wound up, heights.</summary>
        internal const float Back = 0.2f;
        /// <summary>Steps kept at most; a way longer than this and she is put beside them.</summary>
        internal const int Most = 600;
        /// <summary>Off the ground without moving for this long is a place to stop too (a ladder, a wall), s.</summary>
        internal const float Hangs = 0.5f;
        /// <summary>A game calls them landed a little above the ground: they have when they no longer come down (this
        /// little a frame, heights) or after this long, s. A step kept before is a place in the air.</summary>
        internal const float Settled = 0.01f, Settles = 0.1f;
        /// <summary>Off the ground this long, she does not wait for the landing: they are flying or climbing, s.</summary>
        internal const float Flies = 2.5f;
        /// <summary>No step is played slower than this, s: they stood about in the middle of it.</summary>
        internal const float Slowest = 0.25f;
        /// <summary>How much faster than they went she goes when far behind, at most.</summary>
        internal const float Hurry = 1.6f;
        /// <summary>How fast she takes up another pace, shares of theirs a second: a sudden one reads as a jerk.</summary>
        internal const float Eases = 1.5f;

        struct Step
        {
            public float X, Y, Z;
            /// <summary>Time from the step before to this one, s, and the way.</summary>
            public float Took, Way;
            /// <summary>They stood here (or hung still): she may stop.</summary>
            public bool Rest;
        }

        readonly List<Step> steps = new List<Step>();
        // She is on the way from steps[at] to steps[at + 1], this long into it.
        int at;
        float into, still, aloft, landing, pace = 1;
        float lastX, lastY, lastZ, since;
        bool known;

        /// <summary>Where she is.</summary>
        internal float X { get; private set; }
        internal float Y { get; private set; }
        internal float Z { get; private set; }
        internal bool Moving { get; private set; }
        /// <summary>She has a place: none before the player first stands on something.</summary>
        internal bool Known => known;
        /// <summary>She is between two places they stood, off the ground.</summary>
        internal bool Airborne { get; private set; }
        /// <summary>Set by the last <see cref="Follow"/>: she was put somewhere, not walked there.</summary>
        internal bool Put { get; private set; }

        /// <summary>The way still before her, units: to the last place they stood, for a jump they are in the middle
        /// of may yet end where it began.</summary>
        internal float Left
        {
            get
            {
                int end = steps.Count - 1;
                if (aloft <= Flies)
                    while (end > at && !steps[end].Rest) end--;
                float way = 0;
                for (int i = at + 1; i <= end; i++) way += steps[i].Way;
                if (end <= at) return 0;
                if (at + 1 < steps.Count && steps[at + 1].Took > 0) way -= steps[at + 1].Way * (into / steps[at + 1].Took);
                return way;
            }
        }

        /// <summary>Forget the way: the next look puts her beside the player.</summary>
        internal void Clear()
        {
            steps.Clear();
            at = 0;
            into = still = aloft = landing = since = 0;
            known = false;
            Moving = Airborne = false;
        }

        /// <summary>
        /// One frame. The player's feet, whether they stand on something, and their height; she waits
        /// <paramref name="keep"/> behind and sets off when they are <paramref name="start"/> ahead along the way;
        /// further than <paramref name="far"/> she is put beside them.
        /// </summary>
        internal void Follow(float x, float y, float z, bool grounded, float height, float keep, float start, float far, float dt)
        {
            Put = false;
            float size = Math.Max(height, 1e-3f);
            if (known && Apart(x, y, z, lastX, lastY, lastZ) > Jump * size) Clear();
            if (!known)
            {
                // Not in mid-air: she would hang there. The first place they stand is where she appears.
                if (!grounded) return;
                Place(x, y, z);
                return;
            }
            Note(x, y, z, grounded, size, dt);
            if (steps.Count > Most || Left > far)
            {
                if (!grounded) return;
                Clear();
                Place(x, y, z);
                return;
            }
            Walk(keep, start, dt);
        }

        void Place(float x, float y, float z)
        {
            steps.Add(new Step { X = x, Y = y, Z = z, Rest = true });
            X = lastX = x;
            Y = lastY = y;
            Z = lastZ = z;
            known = Put = true;
        }

        void Note(float x, float y, float z, bool grounded, float size, float dt)
        {
            float moved = Apart(x, y, z, lastX, lastY, lastZ), down = lastY - y;
            lastX = x;
            lastY = y;
            lastZ = z;
            since += dt;
            still = moved > 0.02f * size * Math.Min(1, dt * 60) ? 0 : still + dt;
            if (!grounded && aloft <= 0) TookOff(Settled * size);
            if (!grounded) landing = Settles;
            else landing = down > Settled * size ? landing - dt : 0;
            aloft = grounded ? 0 : aloft + dt;
            bool rest = (grounded && landing <= 0) || still >= Hangs;
            if (rest && WindUp(x, y, z, Back * size)) return;
            int l = steps.Count - 1;
            var last = steps[l];
            float way = Apart(x, y, z, last.X, last.Y, last.Z);
            // A landing (or a hold) is a step however near the last one: it is where she may stop.
            if (way < Every * size && !(rest && !last.Rest)) return;
            steps.Add(new Step { X = x, Y = y, Z = z, Way = way, Took = Math.Min(since, Slowest), Rest = rest });
            since = 0;
        }

        /// <summary>They have left the ground: the last steps up, called standing by a game a moment longer, were in the
        /// air already.</summary>
        void TookOff(float little)
        {
            float took = 0;
            for (int i = steps.Count - 1; i > at + 1 && took < Settles; i--)
            {
                var s = steps[i];
                if (!s.Rest || s.Y - steps[i - 1].Y <= little) return;
                took += s.Took;
                s.Rest = false;
                steps[i] = s;
            }
        }

        /// <summary>They are back where they stood before, ahead of her: the way since is dropped.</summary>
        bool WindUp(float x, float y, float z, float near)
        {
            // Never the step she is on, nor the ones up to where she lands.
            int first = into > 0 ? at + 1 : at;
            while (first < steps.Count && !steps[first].Rest) first++;
            // Gone off and come back, not still on the way from there: a game moves its player at the steps of its
            // physics, so the same place comes many pictures in a row.
            int l = steps.Count - 1;
            if (l < first) return false;
            float gone = Apart(x, y, z, steps[l].X, steps[l].Y, steps[l].Z);
            for (int i = l; i > first; i--) gone += steps[i].Way;
            for (int i = first; i < l; i++)
            {
                if (i > first) gone -= steps[i].Way;
                if (gone < 2 * near) return false;
                if (!steps[i].Rest || Apart(x, y, z, steps[i].X, steps[i].Y, steps[i].Z) > near) continue;
                steps.RemoveRange(i + 1, steps.Count - i - 1);
                since = 0;
                return true;
            }
            return false;
        }

        void Walk(float keep, float start, float dt)
        {
            float left = Left;
            if (!Moving && left > start) Moving = true;
            float asked = Moving ? 1 + (Hurry - 1) * Math.Max(0, Math.Min(1, (left - start) / Math.Max(start, 1e-3f))) : 1;
            pace += Math.Max(-Eases * dt, Math.Min(Eases * dt, asked - pace));
            float time = dt * pace;
            // They have jumped and are away already: she comes up to the edge, and waits there.
            bool away = Apart(X, Y, Z, lastX, lastY, lastZ) > start;
            while (Moving && time > 0)
            {
                if (into <= 0 && steps[at].Rest && ((Left <= keep && !away) || !Lands(keep))) Moving = false;
                if (!Moving || at + 1 >= steps.Count) break;
                float need = steps[at + 1].Took - into;
                if (time < need)
                {
                    into += time;
                    time = 0;
                }
                else
                {
                    time -= Math.Max(need, 0);
                    into = 0;
                    at++;
                }
            }
            if (!Moving) pace = 1;
            var a = steps[at];
            float k = 0;
            var b = a;
            if (at + 1 < steps.Count && into > 0)
            {
                b = steps[at + 1];
                k = b.Took > 0 ? into / b.Took : 1;
            }
            X = a.X + (b.X - a.X) * k;
            Y = a.Y + (b.Y - a.Y) * k;
            Z = a.Z + (b.Z - a.Z) * k;
            Airborne = !a.Rest || !b.Rest;
            // The way behind her is of no more use.
            if (at > 64)
            {
                steps.RemoveRange(0, at);
                at = 0;
            }
        }

        /// <summary>From where she stands, the next steps lead to a place to stand, and a jump to one they have left
        /// free: she would land on them. Or they have been off the ground too long to wait for one.</summary>
        bool Lands(float keep)
        {
            for (int i = at + 1; i < steps.Count; i++)
                if (steps[i].Rest)
                    return i == at + 1 || Apart(steps[i].X, steps[i].Y, steps[i].Z, lastX, lastY, lastZ) >= keep;
            return aloft > Flies;
        }

        static float Apart(float ax, float ay, float az, float bx, float by, float bz)
        {
            float dx = ax - bx, dy = ay - by, dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }
}
