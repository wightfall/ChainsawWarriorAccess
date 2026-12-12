using System;
using CWAccess.Game;
using CWAccess.Speech;
using HarmonyLib;

namespace CWAccess.Patches
{
    /// <summary>
    /// Saving and loading. The game says nothing when a save is written (a slot that already had a save looks the same
    /// afterwards) or when a load fails (it stays on the screen): the mod says both.
    /// </summary>
    internal static class SaveLoad
    {
        /// <summary>The slot of a load that started and has not finished; 0 when none.</summary>
        internal static int LoadPending;

        /// <summary>Tests: no load under way.</summary>
        internal static void ResetForTests()
        {
            LoadPending = 0;
        }

        /// <summary>What is said after a save: the slot, and whether an older save there was replaced.</summary>
        internal static string Saved(int slot, bool replaced)
        {
            return Loc.Get(replaced ? "save_replaced" : "save_done", slot);
        }

        /// <summary>
        /// Called every frame on the menus: a load that threw an error (an unreadable save) never reaches its end, and
        /// the game stays where it was without a word.
        /// </summary>
        internal static void CheckLoad()
        {
            if (LoadPending == 0) return;
            int slot = LoadPending;
            LoadPending = 0;
            Audio.CuePlayer.Play(Audio.Cue.Unavailable);
            Speaker.Queue(Loc.Get("load_failed", slot));
        }
    }

    [HarmonyPatch(typeof(CGameManager), nameof(CGameManager.SaveGame))]
    internal static class SaveGamePatch
    {
        private static void Prefix(int slotID, out bool __state)
        {
            __state = false;
            try
            {
                __state = CSaveManager.SaveExists(slotID);
            }
            catch (Exception e)
            {
                Log.Error("SaveGamePatch: " + e.Message);
            }
        }

        private static void Postfix(int slotID, bool __state)
        {
            // A test with the sandbox on: SandboxPatch kept the save back, so the game did not save.
            if (TestSandbox.Holds) return;
            string text = SaveLoad.Saved(slotID, __state);
            GameLog.Add(text);
            Speaker.Queue(text);
        }
    }

    [HarmonyPatch(typeof(CGameManager), nameof(CGameManager.LoadGame))]
    internal static class LoadGamePatch
    {
        private static void Prefix(int slotID)
        {
            SaveLoad.LoadPending = slotID;
        }

        private static void Postfix(int slotID)
        {
            SaveLoad.LoadPending = 0;
            // The game gives up quietly when the save cannot be found: no game was made.
            if (CGameManager.mpGame == null)
            {
                Audio.CuePlayer.Play(Audio.Cue.Unavailable);
                Speaker.Queue(Loc.Get("load_failed", slotID));
            }
        }
    }

    /// <summary>
    /// The end of a game. The game shows the score on the end screen before it adds the time bonus and takes off
    /// wounds, venom and radiation, so the best score it keeps is not the one shown: the mod says the final one.
    /// </summary>
    internal static class EndScore
    {
        /// <summary>The score the end screen shows, the final score, and the changes between them.</summary>
        internal sealed class Result
        {
            public int Shown;
            public int Final;
            public int Time;
            public int Wounds;
            public int Venom;
            public int Radiation;
        }

        /// <summary>The last game's result, until the end screen takes it.</summary>
        internal static Result Last;

        /// <summary>The player of the game that is ending (the game lets go of it at the end).</summary>
        internal static PlayerStats Player;

        /// <summary>Tests: no game ended.</summary>
        internal static void ResetForTests()
        {
            Last = null;
            Player = null;
        }

        /// <summary>The result once, for the end screen.</summary>
        internal static Result Take()
        {
            Result r = Last;
            Last = null;
            return r;
        }

        /// <summary>What is said about the final score; null when it is the one the screen shows.</summary>
        internal static string Describe(Result r)
        {
            if (r == null || r.Final == r.Shown) return null;
            var parts = new System.Collections.Generic.List<string>();
            if (r.Time != 0) parts.Add(Loc.Get("end_score_time", r.Time));
            if (r.Wounds != 0) parts.Add(Loc.Get("end_score_wounds", r.Wounds));
            if (r.Venom != 0) parts.Add(Loc.Get("end_score_venom", r.Venom));
            if (r.Radiation != 0) parts.Add(Loc.Get("end_score_radiation", r.Radiation));
            string text = Loc.Get("end_score_final", r.Final, r.Shown, string.Join(", ", parts.ToArray()));
            // The game never lets the score go below 0.
            if (r.Final == 0 && r.Shown + r.Time - r.Wounds - r.Venom - r.Radiation < 0) text += " " + Loc.Get("end_score_zero");
            return text;
        }
    }

    [HarmonyPatch(typeof(CGameManager), nameof(CGameManager.ExitGame))]
    internal static class ExitGamePatch
    {
        private static void Prefix(out EndScore.Result __state)
        {
            __state = null;
            try
            {
                CGame game = CGameManager.mpGame;
                PlayerStats p = game != null ? game.mpPlayer : null;
                StatsData stats = CStatsManager.Stats;
                if (p == null || stats == null) return;
                // The same sums as the game's ExitGame (it uses the wound multiplier for radiation too).
                __state = new EndScore.Result
                {
                    Shown = p.mnScore,
                    Time = p.mbSecondDeck ? p.mnCurrentTime * stats.TimeMultiplier : 0,
                    Wounds = (p.mnWoundsMax - p.mnWounds) * stats.WoundMultiplier,
                    Venom = p.mnPoison * stats.VenomMultiplier,
                    Radiation = p.mnRadiation * stats.WoundMultiplier,
                };
                EndScore.Player = p;
            }
            catch (Exception e)
            {
                Log.Error("ExitGamePatch: " + e.Message);
            }
        }

        private static void Postfix(EndScore.Result __state)
        {
            if (__state == null || EndScore.Player == null) return;
            __state.Final = EndScore.Player.mnScore;
            EndScore.Player = null;
            EndScore.Last = __state;
        }
    }
}
