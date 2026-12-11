using System;
using CWAccess.Game;
using CWAccess.Speech;
using HarmonyLib;

namespace CWAccess.Patches
{
    /// <summary>
    /// The warning the Sonic Amplifier, the Heat Detector and the Geiger Counter give about the face-down house card is
    /// only a picture: the game shows it when it offers the choices before the card is turned over
    /// (CGame.SetActionButtons in GS_PreAction). It is said and kept in the game log, before the player presses F.
    /// </summary>
    [HarmonyPatch(typeof(CGame), nameof(CGame.SetActionButtons))]
    internal static class FaceDownWarningPatch
    {
        /// <summary>
        /// The card the last warning was said for. The game shows the warning again each time it offers the choices for
        /// the same card (after an item is used, say); it is said once.
        /// </summary>
        private static StatsCardBase warnedFor;

        /// <summary>Tests: no warning said.</summary>
        internal static void ResetForTests()
        {
            warnedFor = null;
        }

        /// <summary>A new house card lies face down: a warning about it is new, even when the deck repeats the same card.</summary>
        internal static void NewCard()
        {
            warnedFor = null;
        }

        internal static void Postfix(CGame __instance)
        {
            try
            {
                string warning = CardText.FaceDownWarning(__instance);
                if (warning == null || ReferenceEquals(__instance.mpCurrentCombat, warnedFor)) return;
                warnedFor = __instance.mpCurrentCombat;
                GameLog.Add(warning);
                Speaker.Queue(warning);
            }
            catch (Exception e)
            {
                Log.Error("FaceDownWarningPatch: " + e);
            }
        }
    }
}
