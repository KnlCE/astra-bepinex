// SPDX-License-Identifier: MIT
using System;

namespace Astra.Bridge
{
    /// <summary>
    /// The law of her GAIT: how a person speeds up, slows down and turns, the same in every game
    /// (astra-reshade's runners/redengine/common/follow.hpp, its runners/unreal AstraUE). Plain
    /// arithmetic in the horizontal plane (x, z) with no Unity, so the tests run it; its face for an
    /// integration is <c>Astra.Sdk.Gait</c>, and the stock follower walks by it.
    /// Why: she sped up unnaturally when she fell behind, as fast as she could to catch up, and too
    /// fast, in every game — her velocity used to ease toward
    /// yours plus 1.2× the gap at 10 units/s², which took her from a stand to MaxSpeed in 0.7 s.
    /// </summary>
    internal static class GaitLaw
    {
        /// <summary>Speeding up at most: 1.5 + 0.22 per unit/s of the speed she is after, 3 at most
        /// (a walk picks up gently, a sprint after a runner harder).</summary>
        internal const float Accel = 1.5f, AccelPer = 0.22f, AccelTop = 3f;
        /// <summary>Slowing down at most (a person stops quicker than she sets off).</summary>
        internal const float Brake = 4.5f;
        /// <summary>How fast that change comes in: gently as she sets off (no jolt), quicker into a stop.</summary>
        internal const float JerkUp = 8f, JerkDown = 15f;
        /// <summary>The speed she wants is closed over about this long.</summary>
        internal const float SpeedTau = 0.6f;
        /// <summary>A turn at speed is an arc: her heading turns at most Lateral / speed, TurnMax from a
        /// stand (radians per second).</summary>
        internal const float Lateral = 4f, TurnMax = 4f;
        /// <summary>Wanting to stand, she stops below this (the ramp's tail alone crept on at
        /// millimetres a second for seconds).</summary>
        internal const float StopSnap = 0.02f;
        /// <summary>She slows into where she stops, gently, from this far ahead (units/s²).</summary>
        internal const float Arrive = 1.5f;

        /// <summary>Her run at its fastest, in her own metres a second (units/s at her size 1): the engine's
        /// sprint, 3.6 strides a second of 1.1 m (1.9 legs), still a run as a person's. Past it the engine plays
        /// the clip faster only to 1.5×, then her stride stretches: at 6.3 (R.E.P.O., catching a sprinting
        /// player up from behind) she lunged 2.4 legs a stride, her feet dragged behind her.</summary>
        internal const float RunTop = 4f;

        /// <summary>Her top speed in this world now, units/s (<see cref="TopFor"/>), set by the driver every
        /// frame before a brain runs. No gait goes faster (<see cref="Step"/>, <see cref="Taken"/>), whoever
        /// walks her; a brain that moves her itself goes no faster either (<c>Astra.Sdk.Gait.Top</c>).</summary>
        internal static float Top = RunTop;

        /// <summary>Her top speed at her size <paramref name="scale"/> (her run scales with her height: the
        /// engine walks her in her own metres), at most the game's <paramref name="maxSpeed"/>. A size or a top
        /// that is no number counts as none.</summary>
        internal static float TopFor(float scale, float maxSpeed)
        {
            float top = RunTop * (scale > 0 && !float.IsInfinity(scale) ? scale : 1f);
            return maxSpeed > 0 && maxSpeed < top ? maxSpeed : top;
        }

        /// <summary>
        /// How much her own paces (her run at its fastest, a stroll, walking up to you) change with the size
        /// <paramref name="size"/> the player set (1 = 100 %). Smaller, by as much as she is smaller: her legs go as
        /// often as ever and her steps are short. Bigger, by its root: her steps are longer AND rarer, as a big
        /// body's are. Why: at half her size she ran beside the player as fast as at her full one, her legs going
        /// twice as often. A size that is no number counts as none.
        /// </summary>
        internal static float PaceAt(float size) =>
            !(size > 0) || float.IsInfinity(size) ? 1 : size < 1 ? size : (float)Math.Sqrt(size);

        /// <summary>One step of her gait toward the velocity she wants (<paramref name="wantX"/>,
        /// <paramref name="wantZ"/>): her <paramref name="heading"/> (radians, from +x toward +z) turns at
        /// most Lateral / speed (TurnMax from a stand), she slows into a sharp turn, and her
        /// <paramref name="speed"/> changes at most Accel up and Brake down, that change
        /// (<paramref name="change"/>, units/s²) coming in at JerkUp / JerkDown — never past the speed
        /// she wants on her way to it, nor past her run (<see cref="Top"/>).</summary>
        internal static void Step(ref float heading, ref float speed, ref float change, float wantX, float wantZ, float dt)
        {
            float wantMag = (float)Math.Sqrt(wantX * wantX + wantZ * wantZ);
            float spWant = 0;
            if (wantMag > 1e-3f)
            {
                float err = Wrap((float)Math.Atan2(wantZ, wantX) - heading);
                float rate = Math.Min(TurnMax, Lateral / Math.Max(speed, 1e-3f)) * dt;
                float turn = Clamp(err, -rate, rate);
                heading += turn;
                err -= turn;
                spWant = Math.Min(wantMag, Top) * Clamp((float)Math.Cos(err), 0, 1);
            }
            float aWant = Clamp((spWant - speed) / SpeedTau, -Brake, Math.Min(AccelTop, Accel + AccelPer * spWant));
            change += Clamp(aWant - change, -JerkDown * dt, JerkUp * dt);
            float sp = speed + change * dt;
            // never past the speed she wants on her way to it (the ramp's own lag)
            if ((change > 0 && speed <= spWant && sp > spWant) || (change < 0 && speed >= spWant && sp < spWant))
            {
                sp = spWant;
                change = 0;
            }
            if (sp <= 0)
            {
                sp = 0;
                change = Math.Max(change, 0);
            }
            if (spWant <= 0 && sp < StopSnap)
            {
                sp = 0;
                change = 0;
            }
            speed = sp;
        }

        /// <summary>The speed she slows into a stop <paramref name="left"/> units on at: Arrive's, begun
        /// her gait's own lag (SpeedTau) earlier — from the plain law she still walked ~0.7 where a
        /// stroll ended and ran 0.3–0.5 past it.</summary>
        internal static float ArriveSpeed(float speed, float left) =>
            (float)Math.Sqrt(2 * Arrive * Math.Max(0, left - speed * SpeedTau));

        /// <summary>
        /// One step of a HALT (<c>Astra.Sdk.FrameContext.Halt</c>): her <paramref name="speed"/> comes down at
        /// Brake, that brake coming in at JerkDown (<paramref name="change"/>, never a push on), her heading
        /// kept, to a stand: about 0.4 units in half a second from a walk at 1.4, 1.4 units in 0.8 s from 3.
        /// Not Step wanting to stand: below Brake × SpeedTau its stop is a tail that creeps on — 2.2 units in
        /// 3 s from 3 units/s, a slide, not a person stopping.
        /// </summary>
        internal static void Halt(ref float speed, ref float change, float dt)
        {
            if (change > 0) change = 0;
            change += Clamp(-Brake - change, -JerkDown * dt, 0);
            speed += change * dt;
            if (!(speed >= StopSnap))
            {
                speed = 0;
                change = 0;
            }
        }

        /// <summary>A stride taken over goes no faster than this many times her top speed (the stock
        /// follower's own ceiling, a little over MaxSpeed after a fast player)...</summary>
        internal const float TakeTop = 1.25f;
        // ...nor than her run (Top): what she carries on in from another's frames is a walk or a run, which she
        // halts from in a step or two (2.3 units from 4). From 8.75 units/s (PEAK: 1.25 × its MaxSpeed 7) she
        // halted 9.7 units on, past the ledge she was meant to stand on.
        /// <summary>The two frames' moves of a stride agree within this, radians (45°): a frame that went
        /// another way than the one before was a placement, not a step.</summary>
        internal const float TakeAgree = (float)(Math.PI / 4);
        /// <summary>A stride is taken over only from a move this many frames and this many real seconds old
        /// at most: after a menu, a pause or a load, she stands.</summary>
        internal const int TakeWithinFrames = 3;
        internal const float TakeWithinSeconds = 0.25f;
        /// <summary>Slower than this (units/s), there is no stride to take over: she stands.</summary>
        internal const float TakeFrom = 0.05f;

        /// <summary>
        /// The stride a brain takes her over in from another (<c>Astra.Sdk.Gait.Moving</c>): her own moves of
        /// the last frame measured (<paramref name="lastX"/>, <paramref name="lastZ"/>, units/s) and of the
        /// frame before it (<paramref name="beforeX"/>, <paramref name="beforeZ"/>; zero when that frame was
        /// not measured or was a cut). True with her <paramref name="heading"/> and <paramref name="speed"/>
        /// when the two agree within TakeAgree: the slower of them, at most TakeTop × <paramref name="top"/>
        /// and at most her run (<see cref="Top"/>), headed the way the last one went. False (she stands) when either is under TakeFrom, the two
        /// part, or the last move is older than TakeWithinFrames frames
        /// (<paramref name="framesSince"/>: 1 is the frame just gone) or TakeWithinSeconds real seconds
        /// (<paramref name="secondsSince"/>). Why: whoever walked her, the brain after it started her from
        /// standing — she stopped dead from 3 units/s and set off again from nothing (R.E.P.O.: a walk
        /// back handed to the stock follower, every time). A placement is one frame's jump, a stride goes
        /// on: the slower of two frames is never a jump's speed.
        /// </summary>
        internal static bool Taken(float lastX, float lastZ, float beforeX, float beforeZ, float top,
            int framesSince, float secondsSince, out float heading, out float speed)
        {
            heading = speed = 0;
            if (framesSince < 1 || framesSince > TakeWithinFrames || !(secondsSince >= 0 && secondsSince <= TakeWithinSeconds)) return false;
            float last = (float)Math.Sqrt(lastX * lastX + lastZ * lastZ);
            float before = (float)Math.Sqrt(beforeX * beforeX + beforeZ * beforeZ);
            // NaN fails every comparison below: no stride.
            if (!(last >= TakeFrom) || !(before >= TakeFrom) || !(top > 0)
                || float.IsInfinity(last) || float.IsInfinity(before) || float.IsInfinity(top)) return false;
            float cos = (lastX * beforeX + lastZ * beforeZ) / (last * before);
            if (!(cos >= (float)Math.Cos(TakeAgree))) return false;
            heading = (float)Math.Atan2(lastZ, lastX);
            speed = Math.Min(Math.Min(last, before), Math.Min(TakeTop * top, Top));
            return true;
        }

        /// <summary>Braking at most this hard, units/s², and only to stand short of a person she nears at speed
        /// (<see cref="HaltShort"/>): a person stops from a jog within a stride or two.</summary>
        internal const float HardBrake = 9f;
        /// <summary>A stop that has to be hard may carry her this far into a person's personal space at most,
        /// units. Not stopped until its edge, she was stopped AT it: what her step took nearer the person was
        /// taken off in one frame, a stop dead from up to 2.3 units/s (R.E.P.O.: 13 times in 23 minutes,
        /// whenever she came up to the player fast).</summary>
        internal const float SpaceGive = 0.4f;

        /// <summary>How far a halt (<see cref="Halt"/>) takes her from <paramref name="speed"/> with
        /// <paramref name="change"/> already in, units, her heading kept (frames of 1/60 s).</summary>
        internal static float HaltDistance(float speed, float change)
        {
            const float dt = 1f / 60f;
            float d = 0;
            for (int i = 0; i < 600 && speed > 0; i++)
            {
                Halt(ref speed, ref change, dt);
                d += speed * dt;
            }
            return d;
        }

        /// <summary>
        /// What of her way goes toward a person's personal space (<paramref name="keep"/> round them): she is
        /// (<paramref name="dx"/>, <paramref name="dz"/>) from them, going (<paramref name="vx"/>, <paramref name="vz"/>).
        /// Her line going into it: <paramref name="closing"/> is her whole speed and <paramref name="room"/> how far
        /// along it before it does (no less than straight to its edge). Inside it already: the part of her speed
        /// toward them, and how far in she is (negative). Her line passing by outside it, or going away: closing 0,
        /// room straight to its edge. Why: taken as the part of her speed toward them, running past a person who
        /// stood she braked for a space her line never went into, and once past them went on again.
        /// </summary>
        internal static void Ahead(float dx, float dz, float vx, float vz, float keep, out float closing, out float room)
        {
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            float speed = (float)Math.Sqrt(vx * vx + vz * vz);
            room = d - keep;
            closing = 0;
            if (!(speed > 1e-4f) || !(d > 1e-4f) || float.IsInfinity(d) || float.IsInfinity(speed)) return;
            // How far along her line its nearest point to them is.
            float along = -(dx * vx + dz * vz) / speed;
            if (!(along > 0)) return;
            if (room <= 0)
            {
                closing = speed * along / d;
                return;
            }
            float miss2 = d * d - along * along, keep2 = keep * keep;
            if (!(miss2 < keep2)) return;
            closing = speed;
            room = along - (float)Math.Sqrt(keep2 - miss2);
        }

        /// <summary>
        /// Nearing a person (<paramref name="closing"/>: the part of her <paramref name="speed"/> toward them,
        /// units/s; <see cref="Ahead"/>) <paramref name="room"/> units outside their personal space: true when her halt has to begin
        /// now for her to stand at its edge — a halt from 3 units/s takes 1.4 units. Why: she came on toward
        /// the player as if to where she meant to stand, 2.3 to 3.4 units off, slowing late; when that place was
        /// near him she reached his personal space still walking, and was stopped dead there.
        /// </summary>
        internal static bool HaltBefore(float speed, float change, float closing, float room, float dt) =>
            closing > 0 && speed > 0 && HaltDistance(speed, change) * (closing / speed) + closing * dt >= room;

        /// <summary>
        /// The fastest she nears a person along her line (<see cref="Ahead"/>) <paramref name="room"/> units outside
        /// their personal space, at <paramref name="speed"/> now: should they stand, she sees it
        /// <paramref name="react"/> seconds on and a halt (<see cref="HaltDistance"/>, the halt <see cref="HaltShort"/>
        /// begins with) stands her at its edge; and catching them up as they go her way at <paramref name="yours"/>,
        /// what she has over their pace she gives up as she arrives anywhere (<see cref="ArriveSpeed"/>) by the room
        /// she needs at their pace — she comes up to it and walks on at their pace, not past it and back. 0 at its
        /// edge or in it. Her line passing beside them (her place as they walk) has nothing to near: nothing holds
        /// her back there. Why: catching a walker (R.E.P.O.: 2 units/s) up from straight behind, she came on at his
        /// pace and a catch-up, 3.2 units/s 2.3 off; he stood, and with 0.7 to stop in she went from 3.2 to a stand
        /// in half a second, at the floor 0.4 into his personal space.
        /// </summary>
        internal static float NearingTop(float room, float yours, float speed, float react)
        {
            if (!(react >= 0) || float.IsInfinity(react)) react = 0;
            float top = StopsIn(room, react);
            if (!(yours > 0) || float.IsInfinity(yours) || !(top > yours)) return top;
            float over = Math.Max(0, (speed >= 0 && !float.IsInfinity(speed) ? speed : 0) - yours);
            return Math.Min(top, yours + ArriveSpeed(over, room - HaltDistance(yours, 0) - yours * react));
        }

        /// <summary>The fastest speed a halt seen <paramref name="react"/> seconds late stops her from within
        /// <paramref name="room"/> units (<see cref="NearingTop"/>).</summary>
        static float StopsIn(float room, float react)
        {
            if (!(room > 0)) return 0;
            float lo = 0, hi = Math.Max(2 * RunTop, 2 * Top);
            if (float.IsInfinity(room) || HaltDistance(hi, 0) + hi * react <= room) return hi;
            for (int i = 0; i < 18; i++)
            {
                float mid = 0.5f * (lo + hi);
                if (HaltDistance(mid, 0) + mid * react <= room) lo = mid;
                else hi = mid;
            }
            return lo;
        }

        /// <summary>
        /// One step of a halt nearing a person <paramref name="room"/> units outside their personal space
        /// (<paramref name="closing"/>: the part of her <paramref name="speed"/> toward them): <see cref="Halt"/>,
        /// or, where that would carry her more than <see cref="SpaceGive"/> into it, a harder brake at once —
        /// enough to stand that far in, <see cref="HardBrake"/> at most. A brain that hands her a halt at the
        /// edge of it at a walk's speed gets a stop within a stride, never one in a frame.
        /// </summary>
        internal static void HaltShort(ref float speed, ref float change, float closing, float room, float dt)
        {
            if (closing > 0 && speed > 0)
            {
                float along = Math.Min(1f, closing / speed);
                float reach = room + SpaceGive;
                if (HaltDistance(speed, change) * along > reach)
                {
                    // Her closing part stands within reach at closing² / (2 × reach); along her heading that is 1/along harder.
                    float need = closing * closing / (2 * Math.Max(reach, 0.05f)) / along;
                    float a = Clamp(need, Brake, HardBrake);
                    change = -a;
                    speed -= a * dt;
                    if (!(speed >= StopSnap))
                    {
                        speed = 0;
                        change = 0;
                    }
                    return;
                }
            }
            Halt(ref speed, ref change, dt);
        }

        /// <summary>An angle brought into (−π, π]: the shorter way round.</summary>
        internal static float Wrap(float a)
        {
            const float Turn = (float)(2 * Math.PI);
            a -= (float)Math.Floor(a / Turn) * Turn;
            return a > Math.PI ? a - Turn : a;
        }

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
