// SPDX-License-Identifier: MIT
using System;
using Astra.Bridge;
using UnityEngine;

namespace Astra.Sdk
{
    /// <summary>A closed door of the game on her way, as the game's <see cref="IDoorHint"/> found it.</summary>
    public struct DoorOnWay
    {
        /// <summary>The game's own: handed back to <see cref="IDoorHint.CanOpen"/>, <see cref="IDoorHint.Open"/> and
        /// <see cref="IDoorHint.IsOpen"/>. The foundation only keeps it.</summary>
        public object Key;
        /// <summary>Where she stands to open it: on her side of it, on ground she walks.</summary>
        public Vector3 At;
        /// <summary>Its far side, where her way goes on.</summary>
        public Vector3 Through;
        /// <summary>What it is called, for the log.</summary>
        public string Name;
    }

    /// <summary>
    /// The doors of this game's level, for the stock follower and any brain that walks her along a path: register
    /// one with <c>astra.UseDoors(...)</c>, read it as <see cref="FrameContext.Doors"/>. Only what the game knows: where a
    /// closed door is, whether she may open it, how. The walk up to it, the stand there and the wait for it to open
    /// are the foundation's (<see cref="DoorWay"/>). A path map passes through a closed door's frame as through an
    /// open one: without this she walks through closed doors. None by default.
    /// </summary>
    public interface IDoorHint
    {
        /// <summary>
        /// The nearest closed door on the leg from <paramref name="from"/> (her feet) to <paramref name="to"/> (her
        /// next corner), into <paramref name="door"/>. False when there is none. Asked every
        /// <see cref="DoorWay.CheckEvery"/> at most while she walks, and for every leg of each way to a spot she
        /// may stroll to (a few ways in one frame); it must not throw (if it does, doors are left out from then on
        /// and it is logged once). A locked door is a closed door too:
        /// <see cref="CanOpen"/> says she may not.
        /// </summary>
        bool TryDoor(Vector3 from, Vector3 to, out DoorOnWay door);

        /// <summary>
        /// Whether she may open it now: not locked, and she acts in this game (alone in it, or whatever rule the game
        /// keeps for what changes its world). <paramref name="standFor"/>: seconds she stands at it first (one of the
        /// game's creatures takes about a second). Asked when she has come to it: again for the same door after it
        /// was a wall for a while, or after her walk started over.
        /// </summary>
        bool CanOpen(in DoorOnWay door, out float standFor);

        /// <summary>Opens it the game's own way, the way every player in the game sees it open. Called once each time
        /// she has stood at it; the same door again when it did not open and she tries it again later, so open it,
        /// never toggle it.</summary>
        void Open(in DoorOnWay door);

        /// <summary>It is open now, whoever opened it. Asked every frame while she walks to it, stands at it or
        /// waits for it.</summary>
        bool IsOpen(in DoorOnWay door);
    }

    /// <summary>What she does on the leg ahead (<see cref="DoorWay.Step"/>).</summary>
    public enum DoorStep
    {
        /// <summary>No closed door on it, or it is open: walk the leg as ever.</summary>
        Walk,
        /// <summary>A closed door: walk to the spot before it and stop there.</summary>
        ToDoor,
        /// <summary>At the door: stand (before it opens, and while it opens).</summary>
        Stand,
        /// <summary>She may not open it, or it did not open: a wall. Stand before it, as held up there; whoever walks
        /// her gives up the way through it as against any wall (a way round, her puff). Never through it.</summary>
        Wall,
    }

    /// <summary>
    /// Her way through the closed doors on her path, one for each walk: the stock follower keeps one, and so does a
    /// brain that walks her along a path itself. Every frame, for the leg from her feet to the corner she heads for:
    /// <code>
    /// var step = doors.Step(f, her, speed, corner, out var aim);
    /// // Walk: walk to corner as ever. ToDoor, Wall: walk to aim and stop there. Stand: stand.
    /// </code>
    /// With no <see cref="FrameContext.Doors"/> it is always <see cref="DoorStep.Walk"/> and costs nothing. The rules —
    /// how near is at the door, how long she stands, how long a door has to open — are the foundation's, the same in
    /// every game.
    /// </summary>
    public sealed class DoorWay
    {
        /// <summary>How often the leg ahead is looked at for a door, seconds.</summary>
        public const float CheckEvery = DoorLaw.CheckEvery;

        /// <summary>Where it says what she meets (a door on her way, open, a wall); null: nowhere.</summary>
        public Action<string> Note;

        /// <summary>Whether she opens the doors on this walk; true by default. False on a stroll, which never opens
        /// a door: a closed door on its way is a wall she stops before (<see cref="DoorStep.Wall"/>), and
        /// <see cref="IDoorHint.CanOpen"/> and <see cref="IDoorHint.Open"/> are not called.</summary>
        public bool OpensDoors { get; set; } = true;

        readonly DoorLaw law = new DoorLaw();
        DoorOnWay door;
        float lookIn;
        bool threw;

        /// <summary>Why the door held is a wall, for the log ("not hers to open now", "would not open in 2 s");
        /// null when it is not one.</summary>
        public string WallBecause => law.Phase == DoorPhase.Wall ? wallBecause : null;

        string wallBecause;
        // The last door said closed on her way, and when: the same one again soon is not said twice.
        Vector3 notedAt;
        float notedUntil;

        /// <summary>The door on the leg she walks (closed, opening, open or a wall); null when none is held.</summary>
        public DoorOnWay? Door => law.Holds ? door : (DoorOnWay?)null;

        /// <summary>A new walk: no door held.</summary>
        public void Reset()
        {
            law.Reset();
            door = default;
            lookIn = 0;
        }

        /// <summary>
        /// One frame of the leg from <paramref name="her"/> (her feet), at <paramref name="speed"/>, to
        /// <paramref name="corner"/>: what she does, and <paramref name="aim"/>, where she walks to
        /// (<paramref name="corner"/> itself for <see cref="DoorStep.Walk"/>, else the spot before the door).
        /// </summary>
        public DoorStep Step(FrameContext f, Vector3 her, float speed, Vector3 corner, out Vector3 aim)
        {
            aim = corner;
            var hint = f?.Doors;
            if (hint == null || threw)
            {
                if (law.Holds) Reset();
                return DoorStep.Walk;
            }
            if (law.Looks && (lookIn -= f.DeltaTime) <= 0)
            {
                lookIn = CheckEvery;
                if (!Look(hint, her, corner)) return DoorStep.Walk;
            }
            if (!law.Holds) return DoorStep.Walk;
            law.Opens = OpensDoors;
            var was = law.Phase;
            DoorPhase phase;
            try
            {
                phase = law.Tick(f.DeltaTime, Flat(door.At - her), speed, hint.IsOpen(in door), out bool arrived, out bool openNow);
                if (arrived)
                {
                    bool may = false;
                    float stand = 0;
                    if (OpensDoors) may = hint.CanOpen(in door, out stand);
                    phase = law.Asked(may, stand);
                    if (!may)
                    {
                        wallBecause = OpensDoors ? "not hers to open now" : "a stroll does not open doors";
                        Note?.Invoke($"door: '{door.Name}' would not open ({wallBecause}); a wall");
                    }
                }
                if (openNow) hint.Open(in door);
            }
            catch (Exception e)
            {
                LeaveOut(e);
                return DoorStep.Walk;
            }
            if (phase != was)
            {
                if (phase == DoorPhase.Open) Note?.Invoke($"door: '{door.Name}' open, on");
                else if (phase == DoorPhase.Wall && was == DoorPhase.Opening)
                {
                    wallBecause = $"would not open in {DoorLaw.OpenLimit:0} s";
                    Note?.Invoke($"door: '{door.Name}' {wallBecause}; a wall");
                }
            }
            switch (phase)
            {
                case DoorPhase.ToDoor:
                    aim = door.At;
                    return DoorStep.ToDoor;
                case DoorPhase.Stand:
                case DoorPhase.Opening:
                    aim = door.At;
                    return DoorStep.Stand;
                case DoorPhase.Wall:
                    aim = door.At;
                    return DoorStep.Wall;
                default:
                    return DoorStep.Walk;
            }
        }

        /// <summary>The leg looked at for a door; false when the hint threw.</summary>
        bool Look(IDoorHint hint, Vector3 her, Vector3 corner)
        {
            try
            {
                if (!hint.TryDoor(her, corner, out var found))
                {
                    law.Looked(false, false, false, Flat(door.At - her), ByLeg(door.At, her, corner));
                    return true;
                }
                // A spot that is not a number would hold her walking to it for good, at a speed that is none.
                if (!Placed(found))
                {
                    LeaveOut(NotPlaced(found));
                    return false;
                }
                bool same = law.Holds && Flat(found.At - door.At) <= DoorLaw.SameWithin;
                bool open = hint.IsOpen(in found);
                law.Looked(true, same, open);
                if (!same)
                {
                    door = found;
                    if (!open && (Flat(found.At - notedAt) > DoorLaw.SameWithin || Time.time > notedUntil))
                    {
                        notedAt = found.At;
                        notedUntil = Time.time + 5f;
                        Note?.Invoke($"door: '{found.Name}' closed on her way, {Flat(found.At - her):0.0} m ahead; she opens it");
                    }
                }
                return true;
            }
            catch (Exception e)
            {
                LeaveOut(e);
                return false;
            }
        }

        /// <summary>The hint threw, or gave a door with a spot that is not a number: doors are left out from now
        /// on, by this walk and by any other look that goes through it (<see cref="HintFailed"/>).</summary>
        internal bool HintFailed => threw;

        /// <summary>The door's spot is a number: a hint may give NaN for a door it could not place.</summary>
        internal static bool Placed(in DoorOnWay door) => DoorLaw.Placed(door.At.x, door.At.y, door.At.z);

        internal static Exception NotPlaced(in DoorOnWay door) =>
            new ArgumentException($"door '{door.Name}' has a spot that is not a number ({door.At})");

        /// <summary>Doors left out from now on, said once.</summary>
        internal void LeaveOut(Exception e)
        {
            if (threw) return;
            threw = true;
            Reset();
            AstraSdk.Warn?.Invoke($"the door hint failed ({e.GetType().Name}: {e.Message}); doors are left out from now on");
        }

        static float Flat(Vector3 v) => new Vector3(v.x, 0, v.z).magnitude;

        /// <summary>The leg from <paramref name="her"/> to <paramref name="corner"/> passes within
        /// <see cref="DoorLaw.KeepBy"/> of <paramref name="at"/> (flat), ahead of her.</summary>
        static bool ByLeg(Vector3 at, Vector3 her, Vector3 corner)
        {
            var leg = new Vector2(corner.x - her.x, corner.z - her.z);
            var to = new Vector2(at.x - her.x, at.z - her.z);
            float len2 = leg.sqrMagnitude;
            if (len2 < 1e-4f) return false;
            float t = Vector2.Dot(to, leg) / len2;
            if (t <= 0f) return false;
            return (to - leg * Mathf.Min(1f, t)).magnitude <= DoorLaw.KeepBy;
        }
    }
}
