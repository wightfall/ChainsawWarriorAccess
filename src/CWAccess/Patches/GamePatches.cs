using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CWAccess.Game;
using CWAccess.Speech;
using HarmonyLib;
using UnityEngine;

namespace CWAccess.Patches
{
    /// <summary>The game's message box: almost every event of a turn is written here.</summary>
    [HarmonyPatch(typeof(CMessageBoxOverlay), nameof(CMessageBoxOverlay.SetText))]
    internal static class MessageBoxPatch
    {
        public static string Last = string.Empty;
        public static float LastTime = -10f;

        /// <summary>Tests: no message yet.</summary>
        internal static void ResetForTests()
        {
            Last = string.Empty;
            LastTime = -10f;
        }

        internal static void Postfix(string generalText, string modText, string roundText)
        {
            try
            {
                string text = TextUtil.Join(generalText, modText, roundText);
                if (text.Length == 0) return;
                Last = text;
                LastTime = Clock.Now;
                GameLog.Add(text);
                Speaker.Queue(text);
            }
            catch (Exception e)
            {
                Log.Error("MessageBoxPatch: " + e);
            }
        }
    }

    /// <summary>Remembers the dice of each visible roll so it can be said after the roll.</summary>
    internal static class Dice
    {
        public static readonly List<int> Pending = new List<int>();
        public static string LastRoll = string.Empty;

        /// <summary>Patched rolls under way (a roll inside a roll keeps its dice for the outer one).</summary>
        public static int Depth;

        /// <summary>Tests: no roll yet.</summary>
        internal static void ResetForTests()
        {
            Pending.Clear();
            LastRoll = string.Empty;
            Depth = 0;
        }

        public static void Announce(string text)
        {
            LastRoll = text;
            GameLog.Add(text);
            Audio.CuePlayer.Play(Audio.Cue.Dice);
            if (Settings.AnnounceDice.Value) Speaker.Queue(text);
        }

        /// <summary>A patched roll starts; the outermost one forgets the dice of earlier rolls.</summary>
        internal static void Begin()
        {
            if (Depth <= 0)
            {
                Depth = 0;
                Pending.Clear();
            }
            Depth++;
        }

        /// <summary>
        /// A patched roll ended normally. The outermost roll gets the dice shown since it began (and they are forgotten);
        /// a roll inside another gets null.
        /// </summary>
        internal static List<int> End()
        {
            if (Depth > 0) Depth--;
            if (Depth > 0) return null;
            var values = new List<int>(Pending);
            Pending.Clear();
            return values;
        }

        /// <summary>
        /// A patched roll stopped with an exception, so its postfix never ran. Without this the count of rolls under way
        /// would stay up and every later roll would be silent.
        /// </summary>
        internal static void Abandon()
        {
            if (Depth > 0) Depth--;
            if (Depth == 0) Pending.Clear();
        }

        /// <summary>
        /// The player's roll (CGameManager.DiceRoll): "Dice: 4. Plus 18 makes 22.", "Dice: 2 and 5, total 7." or, for
        /// several tries of which the best counts (character creation, 3x1d6+6), "Rolls: 2, 6 and 1, best 6. Plus 6 makes 12."
        /// </summary>
        internal static string PlayerText(IList<int> values, int numRolls, int extra, int result)
        {
            string text;
            if (numRolls > 1) text = Loc.Get("dice_best_of", JoinValues(values), result - extra);
            else if (values.Count == 1) text = Loc.Get("dice_one", values[0]);
            else text = Loc.Get("dice_many", JoinValues(values), result - extra);
            if (extra != 0) text += " " + Loc.Get("dice_plus", extra, result);
            return text;
        }

        /// <summary>The enemy's roll (CGameManager.EnemyDiceRoll): "Enemy dice: 3 and 5, total 8." (its rating is added later).</summary>
        internal static string EnemyText(IList<int> values, int extra, int result)
        {
            return Loc.Get("dice_enemy", JoinValues(values), result - extra);
        }

        /// <summary>"2, 6 and 1".</summary>
        public static string JoinValues(IList<int> values)
        {
            var s = new string[values.Count];
            for (int i = 0; i < values.Count; i++) s[i] = values[i].ToString();
            if (s.Length <= 1) return s.Length == 1 ? s[0] : string.Empty;
            return string.Join(", ", s, 0, s.Length - 1) + " " + Loc.Get("and") + " " + s[s.Length - 1];
        }
    }

    [HarmonyPatch(typeof(DiceRoller), nameof(DiceRoller.SetDice))]
    internal static class DiceRollerPatch
    {
        internal static void Prefix(int diceRoll)
        {
            Dice.Pending.Add(diceRoll);
        }
    }

    [HarmonyPatch(typeof(CGameManager), nameof(CGameManager.DiceRoll))]
    internal static class PlayerDicePatch
    {
        internal static void Prefix()
        {
            Dice.Begin();
        }

        internal static void Postfix(int numRolls, int extra, bool rollDice, int __result)
        {
            List<int> values = Dice.End();
            // Rolls the game does not show (rollDice false) put no dice on the board and are not said.
            if (values == null || !rollDice || values.Count == 0) return;
            try
            {
                Dice.Announce(Dice.PlayerText(values, numRolls, extra, __result));
            }
            catch (Exception e)
            {
                Log.Error("PlayerDicePatch: " + e);
            }
        }

        internal static void Finalizer(Exception __exception)
        {
            if (__exception != null) Dice.Abandon();
        }
    }

    [HarmonyPatch(typeof(CGameManager), nameof(CGameManager.EnemyDiceRoll))]
    internal static class EnemyDicePatch
    {
        internal static void Prefix()
        {
            Dice.Begin();
        }

        internal static void Postfix(int extra, int __result)
        {
            List<int> values = Dice.End();
            if (values == null || values.Count == 0) return;
            try
            {
                Dice.Announce(Dice.EnemyText(values, extra, __result));
            }
            catch (Exception e)
            {
                Log.Error("EnemyDicePatch: " + e);
            }
        }

        internal static void Finalizer(Exception __exception)
        {
            if (__exception != null) Dice.Abandon();
        }
    }

    /// <summary>Card turned over: read its front.</summary>
    [HarmonyPatch(typeof(CGame), nameof(CGame.FlipCard))]
    internal static class FlipCardPatch
    {
        public static bool Flipped;

        /// <summary>Tests: no card turned over, no tutorial box shown, no warning said.</summary>
        internal static void ResetForTests()
        {
            Flipped = false;
            // The test base resets the house card's patches through this one.
            TutorialBoxPatch.ResetForTests();
            FaceDownWarningPatch.ResetForTests();
        }

        internal static void Postfix(CGame __instance)
        {
            Flipped = true;
            try
            {
                HouseCard shown = __instance.mpHouseCard;
                StatsCardBase card = UnityObj.Alive(shown) ? shown.mpStatsCard : null;
                if (card == null) return;
                Audio.CuePlayer.Play(Audio.Cue.CardTurn);
                Audio.CuePlayer.Play(card.Class == "Enemy" ? Audio.Cue.Enemy : card.Class == "Trap" ? Audio.Cue.Trap : Audio.Cue.SafeRoom);
                string full = CardText.Full(card, CardText.EscapableNow(__instance, card));
                GameLog.Add(full);
                Speaker.Queue(Settings.FullCardOnTurn.Value ? full : CardText.Short(card));
            }
            catch (Exception e)
            {
                Log.Error("FlipCardPatch: " + e);
            }
        }
    }

    /// <summary>New card at the top of the deck (face down).</summary>
    [HarmonyPatch(typeof(CGame), nameof(CGame.SetCard))]
    internal static class SetCardPatch
    {
        internal static void Postfix(CGame __instance)
        {
            FlipCardPatch.Flipped = false;
            FaceDownWarningPatch.NewCard();
            try
            {
                if (__instance.mpCurrentCard == null) return;
                // Escaping the building calls SetCard outside the GS_SetCard state and reshuffles the deck right after it
                // (CGameManager.DoAction, AT_EndTurn): that card is never met, so it is not announced.
                if (__instance.meGameState != EGameState.GS_SetCard) return;
                string text = CardText.Room(__instance.mpCurrentCard);
                GameLog.Add(text);
                Audio.CuePlayer.Play(Audio.Cue.Room);
                if (Settings.AnnounceRoom.Value) Speaker.Queue(text);
            }
            catch (Exception e)
            {
                Log.Error("SetCardPatch: " + e);
            }
        }
    }

    /// <summary>A different enemy became the current opponent (multiple enemies, wandering monsters).</summary>
    [HarmonyPatch(typeof(HouseCard), nameof(HouseCard.SetCardData))]
    internal static class HouseCardPatch
    {
        internal static void Postfix(HouseCard __instance, StatsCardBase theCard, bool bPrefabFlip)
        {
            try
            {
                // Only the board's card (card screens make cards of their own), and only when the game swaps in a new
                // opponent face up; a new card turned over is FlipCardPatch's.
                if (!G.InGame || theCard == null || !bPrefabFlip || !UnityObj.Same(__instance, G.Game.mpHouseCard)) return;
                if (G.Game.mpCurrentCard == theCard) return;
                Audio.CuePlayer.Play(theCard.Class == "Enemy" ? Audio.Cue.Enemy : Audio.Cue.CardTurn);
                // Escape follows the fight on the board, not the flag passed here: for a wandering zombie the game passes
                // the zombie's own, which it does not use when it offers Escape.
                string full = CardText.Full(theCard, CardText.EscapableNow(G.Game, theCard));
                GameLog.Add(full);
                Speaker.Queue(Settings.FullCardOnTurn.Value ? full : CardText.Short(theCard));
            }
            catch (Exception e)
            {
                Log.Error("HouseCardPatch: " + e);
            }
        }
    }

    /// <summary>Tutorial boxes that point at parts of the screen: their texts are read too, and kept in the game log.</summary>
    [HarmonyPatch(typeof(CGameManager), nameof(CGameManager.ShowTutorialBox))]
    internal static class TutorialBoxPatch
    {
        /// <summary>The text of the tutorial box on screen; empty when none is shown.</summary>
        public static string Current = string.Empty;

        /// <summary>Tests: no tutorial box shown.</summary>
        internal static void ResetForTests()
        {
            Current = string.Empty;
        }

        internal static void Postfix(string tutorialNo, bool bHide)
        {
            if (bHide)
            {
                Current = string.Empty;
                return;
            }
            if (tutorialNo == null) return;
            try
            {
                Read(Labels(tutorialNo));
            }
            catch (Exception e)
            {
                Log.Error("TutorialBoxPatch: " + e);
            }
        }

        /// <summary>
        /// The texts of a tutorial box go into the game log, where the last tip can be read again (L opens at the newest
        /// entry), and are said unless the setting is off: settings silence speech only.
        /// </summary>
        internal static void Read(IEnumerable<string> labels)
        {
            var parts = new List<string>();
            foreach (string label in labels)
            {
                string s = TextUtil.Clean(label);
                // Lone numbers belong to the pictures in the box (example stat values).
                if (s.Length > 0 && !IsNumber(s) && !parts.Contains(s)) parts.Add(s);
            }
            string text = TextUtil.Join(parts);
            if (text.Length == 0) return;
            Current = text;
            GameLog.Add(text);
            if (Settings.ReadTutorials.Value) Speaker.Queue(text);
        }

        internal static bool IsNumber(string s)
        {
            foreach (char c in s)
            {
                if (!char.IsDigit(c) && c != '+' && c != '-' && c != '/' && c != ' ') return false;
            }
            return true;
        }

        /// <summary>The texts of the labels shown in the box.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static List<string> Labels(string tutorialNo)
        {
            var texts = new List<string>();
            GameObject root = GameObject.Find("UI Root (2D)");
            if (root == null) return texts;
            Transform box = root.transform.FindChild("2D Camera/TutorialOverlay/GUILayer/Anchor - Center/TutorialBoxOverlay0" + tutorialNo);
            if (box == null) return texts;
            foreach (UILabel l in box.GetComponentsInChildren<UILabel>()) texts.Add(l.text);
            return texts;
        }
    }


    /// <summary>NGUI's own keyboard handling (Enter clicks the last clicked button, WASD/arrows move sliders) would fight the mod.</summary>
    [HarmonyPatch(typeof(UICamera), nameof(UICamera.ProcessOthers))]
    internal static class NguiKeyboardPatch
    {
        private static bool Prefix()
        {
            return false;
        }
    }
}
