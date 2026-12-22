// SPDX-License-Identifier: MIT
using System;

namespace Astra.Bridge
{
    /// <summary>
    /// What of a 2D game's player is the player: the picture whose layer she shares, and the height she is sized
    /// to. Games hang curtains, glows and effects on their player, and give them a collision shape often half as
    /// tall as what is drawn. Pure.
    /// </summary>
    internal struct FlatLook
    {
        /// <summary>A part longer than this many of the player's shapes is no part of their body.</summary>
        internal const float Curtain = 4f;
        /// <summary>A picture taller than this many shapes counts as this many: the rest is an effect.</summary>
        internal const float Tallest = 2f;

        /// <summary>The longest a part may be, units; the largest part so far.</summary>
        float limit, most;

        /// <summary>Begin a look at the parts of a player whose shape is this wide and tall; 0 when unknown.</summary>
        internal static FlatLook At(float width, float height)
        {
            float side = Math.Max(width, height);
            return new FlatLook { limit = side > 0 ? Curtain * side : float.MaxValue };
        }

        /// <summary>This part is the player's body as far as seen: the largest yet that is not a curtain.</summary>
        internal bool Better(float width, float height)
        {
            float size = width * height;
            if (size <= most || Math.Max(width, height) > limit) return false;
            most = size;
            return true;
        }

        /// <summary>Their height: the tallest picture seen while they stood (<paramref name="seen"/>, 0 for none), at
        /// least the shape. The tallest and not the present one, or she would swell with every pose.</summary>
        internal static float Tall(float seen, float picture, float shape) =>
            Math.Max(shape, Math.Max(seen, Math.Min(picture, Tallest * shape)));

        /// <summary>The most of the picture's height she takes beside a giant of a hero.</summary>
        internal const float Most = 0.5f;

        /// <summary>As tall as the player, up to <see cref="Most"/> of what the camera shows: a 2D game's units are any
        /// size, so only the picture says who is a giant. <paramref name="view"/>: the height the camera shows where
        /// the player is, the most of it seen (a camera closing in must not shrink her); 0 for unknown.</summary>
        internal static float Beside(float player, float view) => view > 0 ? Math.Min(player, Most * view) : player;

        /// <summary>How much height a camera shows at <paramref name="away"/> before it.</summary>
        internal static float View(bool flatLens, float halfHeight, float fovY, float away) =>
            flatLens ? 2 * halfHeight : away > 0 ? 2 * away * (float)Math.Tan(fovY * Math.PI / 360) : 0;

        /// <summary>
        /// How tall her character is drawn, as a share of the height the lens is laid for: a chibi about half. Read
        /// off her pictures, for in a 2D game she is as tall as the player whatever she wears: its hero may be a
        /// chibi too. The first picture's at once; then only another height kept standing (another character).
        /// </summary>
        internal struct Drawn
        {
            /// <summary>0 until seen.</summary>
            internal float Tall;
            double since;
            bool other;

            internal void See(float tall, bool stands, double now)
            {
                if (tall < 0.15f) return;
                if (Tall <= 0) Tall = tall;
                bool differs = stands && Math.Abs(tall - Tall) > 0.06f * Tall;
                if (!differs || !other) since = now;
                other = differs;
                if (!differs || now - since < 1) return;
                Tall = tall;
                other = false;
            }
        }

        /// <summary>
        /// When the player's height may be read off their picture: once they have stood without rising or sinking for
        /// <see cref="Settles"/>. In a jump the picture and the shape are of different moments, and the gap between
        /// them reads as height.
        /// </summary>
        internal struct Calm
        {
            internal const float Settles = 0.2f;
            float lastY, still;

            internal bool Step(float feetY, bool grounded, float shape, float dt)
            {
                still = grounded && Math.Abs(feetY - lastY) < 0.005f * shape ? still + dt : 0;
                lastY = feetY;
                return still >= Settles;
            }
        }
    }
}
