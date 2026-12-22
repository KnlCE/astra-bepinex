// SPDX-License-Identifier: MIT
// A readability shard of Driver: a 2D game, where she is one of the game's own sprites (WorldCard) and goes the
// way the player went (FlatFollower).
using System;
using System.Runtime.CompilerServices;
using Astra.Bridge;
using UnityEngine;

namespace Astra.Unity
{
    public sealed partial class Driver
    {
        readonly WorldCard card = new WorldCard();
        readonly Feature showing = new Feature("her picture in a 2D game");
        Action<Camera> showCard;
        /// <summary>This game is a 2D one.</summary>
        bool flat;
        bool cardShown, sizedToPlayer, sizedToPicture;

        /// <summary>Is the game flat? Said by the player's config, then the integration, then by the player the
        /// foundation found; with none found (a menu, a load) it stays as it was.</summary>
        void StepFlat()
        {
            bool now = flat;
            string said = (settings.Flat.Value ?? "auto").Trim().ToLowerInvariant();
            if (said == "on" || said == "off") now = said == "on";
            else if (integration?.Defaults.Flat is bool given) now = given;
            else if (frame.Player?.Root != null) now = playerDefaulted && defaultPlayer.Flat;
            now &= !showing.Off;
            if (now == flat) return;
            flat = now;
            her.Placed = false; // another follower's: she is placed anew
            if (compositor != null)
            {
                compositor.Show = wasShown && !flat;
                compositor.Reset(ring?.Counter ?? 0);
            }
            card.Reset(ring?.Counter ?? 0);
            log.LogInfo(flat ? "a 2D game: she is one of its sprites" : "a 3D game: she is drawn into the camera's picture");
        }

        /// <summary>Her card, before <paramref name="cam"/> draws the game's sprites.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        void ShowCard(Camera cam)
        {
            // Not before her size is known: she would swell before their eyes.
            cardShown = flat && wasShown && her.Placed && (matched >= 0 || !sizedToPlayer);
            card.Update(ring, shots, cam, frame.Player?.Root, her.Position, HerHeight * scale, cardShown);
        }
    }
}
