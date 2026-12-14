// SPDX-License-Identifier: MIT
using System;

namespace Astra.Bridge
{
    /// <summary>Where her way through a closed door is.</summary>
    internal enum DoorPhase
    {
        /// <summary>No closed door on the leg ahead.</summary>
        None,
        /// <summary>A closed door on the leg: she walks to the spot before it and stops there.</summary>
        ToDoor,
        /// <summary>At the door, standing as long as the game says before she opens it.</summary>
        Stand,
        /// <summary>Opened: waiting for the game to say it is open.</summary>
        Opening,
        /// <summary>It is open: she walks on through it.</summary>
        Open,
        /// <summary>She may not open it, or it did not open: it is a wall. She stands before it, and whoever walks
        /// her treats that as being held up (a step aside, her puff).</summary>
        Wall,
    }

    /// <summary>
    /// Her way through a closed door of the game on the leg she walks: up to the spot before it, a stand there as
    /// long as the game says (one of its creatures takes about a second), the game opens it, and on through it
    /// once it is open. A door she may not open (locked, someone else's game) or that does not open in
    /// <see cref="OpenLimit"/> is a wall: she never walks through it. A path map passes through a closed door's
    /// frame as through an open one, so a walk along the path went through closed doors. Plain arithmetic with no
    /// Unity, so the tests run it; <c>Astra.Sdk.DoorWay</c> keeps one per walk.
    /// </summary>
    internal sealed class DoorLaw
    {
        /// <summary>How often the leg ahead is looked at for a door, seconds.</summary>
        internal const float CheckEvery = 0.25f;
        /// <summary>This near the spot before the door (flat) and slower than <see cref="SlowerThan"/>, she is at
        /// it, metres.</summary>
        internal const float OpenWithin = 0.6f;
        /// <summary>Her speed under this, she stands, metres a second.</summary>
        internal const float SlowerThan = 0.2f;
        /// <summary>The longest she stands at a door before she opens it, whatever the game says, seconds.</summary>
        internal const float StandMax = 3f;
        /// <summary>Opened, it is open within this or it is a wall, seconds.</summary>
        internal const float OpenLimit = 2f;
        /// <summary>A door that was a wall is not tried again for this long, seconds.</summary>
        internal const float WallFor = 10f;
        /// <summary>A door whose spot before it is this near the one held is the same door, metres.</summary>
        internal const float SameWithin = 0.5f;
        /// <summary>Walking up to a door and this near the spot before it (flat), a look along the leg that misses
        /// it keeps it while the leg still passes by it (<see cref="KeepBy"/>): near a door the line to her next
        /// corner can pass just by its edge, and letting it go there and taking it up again had her walk to and
        /// fro a metre short of it, metres. A leg that turned away from it (you went back) lets it go: kept, she
        /// walked away from you to open a door nobody went through.</summary>
        internal const float KeepWithin = 2.5f;
        /// <summary>The leg passes this near the spot before the door (flat, ahead of her), metres; and within this
        /// of the spot she keeps it whichever way the leg goes (she is at it).</summary>
        internal const float KeepBy = 1f;

        float standFor, stood, waited, wallLeft;

        /// <summary>Whether she opens doors on this walk (a stroll does not). False: a door she comes to is a wall,
        /// and one she stands at is never opened (<see cref="Tick"/>'s openNow stays false) but turns a wall.</summary>
        internal bool Opens { get; set; } = true;

        /// <summary>Where she is with the door held.</summary>
        internal DoorPhase Phase { get; private set; }

        /// <summary>A door is held: one seen on the leg, walked to, stood at, opened, open or a wall.</summary>
        internal bool Holds => Phase != DoorPhase.None;

        /// <summary>The leg ahead is looked at again for a door: none held, walking to one (the leg may have moved
        /// off it), or walking on through an open one (past it, the next).</summary>
        internal bool Looks => Phase == DoorPhase.None || Phase == DoorPhase.ToDoor || Phase == DoorPhase.Open;

        /// <summary>A door's spot is a number on every axis. One that is not (a hint's NaN for a door it could not
        /// place) is a failed hint: walking to it, the distance never fell under <see cref="OpenWithin"/> and her
        /// speed toward it was NaN.</summary>
        internal static bool Placed(float x, float y, float z) =>
            !float.IsNaN(x) && !float.IsInfinity(x) && !float.IsNaN(y) && !float.IsInfinity(y)
            && !float.IsNaN(z) && !float.IsInfinity(z);

        /// <summary>A new walk: no door held.</summary>
        internal void Reset()
        {
            Phase = DoorPhase.None;
            standFor = stood = waited = wallLeft = 0;
        }

        /// <summary>
        /// What the look at the leg found: <paramref name="found"/> a closed door, <paramref name="same"/> the one
        /// held (its spot before it within <see cref="SameWithin"/>), <paramref name="isOpen"/> it is open already;
        /// <paramref name="toSpot"/>, her distance from the held door's spot (flat); <paramref name="byLeg"/>, the leg
        /// still passes by that spot ahead of her (within <see cref="KeepBy"/>). A door held is let go when the leg
        /// no longer has it, unless she is walking up to it within <see cref="KeepWithin"/> and the leg passes by
        /// it, or she is at it; another one is taken up from the start. The one held, open, and found shut again
        /// (you, or one of the game's creatures, closed it): she walks up to it again.
        /// </summary>
        internal void Looked(bool found, bool same, bool isOpen, float toSpot = float.MaxValue, bool byLeg = true)
        {
            if (!found)
            {
                // Past the door, or the leg moved off it: none held. A wall is kept while it lasts (the leg comes
                // back to it while she stands before it), and so is a door she is about to reach on her way.
                if (Phase == DoorPhase.Wall) return;
                if (Phase == DoorPhase.ToDoor && toSpot <= KeepWithin && (byLeg || toSpot <= KeepBy)) return;
                Reset();
                return;
            }
            if (same && Holds)
            {
                if (Phase == DoorPhase.Open && !isOpen)
                {
                    Reset();
                    Phase = DoorPhase.ToDoor;
                }
                return;
            }
            Reset();
            Phase = isOpen ? DoorPhase.Open : DoorPhase.ToDoor;
        }

        /// <summary>
        /// One frame with a door held: <paramref name="toSpot"/> metres from the spot before it (flat), her
        /// <paramref name="speed"/>, whether it <paramref name="isOpen"/> (asked every frame: you, or one of the
        /// game's creatures, may open it first). True in <paramref name="arrived"/> the frame she has come to it:
        /// ask the game then whether she may open it and how long she stands, and say it with <see cref="Asked"/>.
        /// True in <paramref name="openNow"/> the one frame the game is to open it. Returns where she is.
        /// </summary>
        internal DoorPhase Tick(float dt, float toSpot, float speed, bool isOpen, out bool arrived, out bool openNow)
        {
            arrived = openNow = false;
            if (isOpen && Holds) return Phase = DoorPhase.Open;
            switch (Phase)
            {
                case DoorPhase.ToDoor:
                    arrived = toSpot <= OpenWithin && speed < SlowerThan;
                    return Phase;
                case DoorPhase.Stand:
                    // Her walk stopped opening doors while she stood here: it is a wall, never opened.
                    if (!Opens) return Wall();
                    stood += dt;
                    if (stood < standFor) return Phase;
                    openNow = true;
                    waited = 0;
                    return Phase = DoorPhase.Opening;
                case DoorPhase.Opening:
                    waited += dt;
                    return waited > OpenLimit ? Wall() : Phase;
                case DoorPhase.Wall:
                    wallLeft -= dt;
                    // Tried again once it has stood long enough: she is before it already, so she is there.
                    if (wallLeft <= 0) Phase = DoorPhase.ToDoor;
                    return Phase;
                default:
                    return Phase;
            }
        }

        /// <summary>The game's answer, the frame she came to the door: <paramref name="mayOpen"/> (unlocked, she
        /// acts in this game), and <paramref name="standSeconds"/> she stands before she opens it (at most
        /// <see cref="StandMax"/>). May not: a wall.</summary>
        internal DoorPhase Asked(bool mayOpen, float standSeconds)
        {
            if (Phase != DoorPhase.ToDoor) return Phase;
            if (!mayOpen || !Opens) return Wall();
            standFor = float.IsNaN(standSeconds) ? 0 : Math.Max(0, Math.Min(StandMax, standSeconds));
            stood = 0;
            return Phase = DoorPhase.Stand;
        }

        /// <summary>A wall from now, for <see cref="WallFor"/>.</summary>
        DoorPhase Wall()
        {
            wallLeft = WallFor;
            return Phase = DoorPhase.Wall;
        }
    }
}
