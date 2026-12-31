using System.Collections.Generic;
using UnityEngine;

namespace CWAccess.Game
{
    /// <summary>Read access to the game's screen manager and current game.</summary>
    internal static class G
    {
        public static CGame Game => CGameManager.mpGame;

        public static bool InGame => CGameManager.mpGame != null && CGameManager.mpGame.mpPlayer != null;

        /// <summary>The active screen object (menu page, game board...).</summary>
        public static CGameScreen CurrentScreen => R.GetStatic<CGameScreen>(typeof(CUIManager), "mpCurrentScreen");

        /// <summary>The name the game registered the active screen under ("MainMenu", "Game", "Pause"...).</summary>
        public static string CurrentScreenName
        {
            get
            {
                GameObject cur = UnityObj.GameObjectOf(CurrentScreen);
                if (!UnityObj.Alive(cur)) return null;
                var screens = R.GetStatic<Dictionary<string, GameObject>>(typeof(CUIManager), "mGameScreens");
                if (screens == null) return null;
                foreach (KeyValuePair<string, GameObject> kv in screens)
                {
                    if (UnityObj.Same(kv.Value, cur)) return kv.Key;
                }
                return null;
            }
        }

        public static bool IsOverlayActive(string name)
        {
            var overlays = R.GetStatic<Dictionary<string, GameObject>>(typeof(CUIManager), "mGameOverlays");
            if (overlays == null || !overlays.TryGetValue(name, out GameObject go) || !UnityObj.Shown(go)) return false;
            // What CUIManager.IsActiveOverlay asks: is it one of the overlays open now.
            var open = R.GetStatic<List<GameObject>>(typeof(CUIManager), "mlCurrentOverlays");
            if (open == null) return false;
            foreach (GameObject o in open)
            {
                if (UnityObj.Same(o, go)) return true;
            }
            return false;
        }

        public static CUIScreen Hud => InGame ? Game.mpUIScreen : null;

        /// <summary>The game's message box; null before the game has made its overlays.</summary>
        public static CMessageBoxOverlay MessageBox
        {
            get
            {
                // CUIManager.GetOverlay fails while the game has no overlays at all (before its first scene).
                var overlays = R.GetStatic<Dictionary<string, GameObject>>(typeof(CUIManager), "mGameOverlays");
                if (overlays == null || !overlays.TryGetValue("MessageBox", out GameObject go)) return null;
                return UnityObj.Get<CMessageBoxOverlay>(go);
            }
        }

        /// <summary>The text currently shown in the game's message box.</summary>
        public static string MessageText
        {
            get
            {
                CMessageBoxOverlay box = MessageBox;
                if (!UnityObj.Alive(box)) return string.Empty;
                // SetText puts the main text into mpModifier and the extra lines into mpGeneral / mpRound.
                return TextUtil.Join(LabelText(R.Get<UILabel>(box, "mpModifier")), LabelText(R.Get<UILabel>(box, "mpGeneral")),
                    LabelText(R.Get<UILabel>(box, "mpRound")));
            }
        }

        public static string LabelText(UILabel l)
        {
            return !UnityObj.Alive(l) ? string.Empty : TextUtil.Clean(l.text);
        }

        /// <summary>A text of the game's table as it is on screen (English, not translated for speech).</summary>
        public static string ScreenText(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            string t = CLocalisationManager.GetText(key);
            if (t == null || t.StartsWith("Cannot find Localication Text")) return string.Empty;
            return TextUtil.CleanRaw(t);
        }

        public static string Text(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            string t = CLocalisationManager.GetText(key);
            // The game answers unknown keys with an error sentence.
            if (t == null || t.StartsWith("Cannot find Localication Text")) return string.Empty;
            return TextUtil.CleanRaw(GameText.ForKey(key, t));
        }

        /// <summary>The four action buttons of the game board, in order, with their actions.</summary>
        public static EActionType[] Actions
        {
            get
            {
                CUIScreen hud = Hud;
                return !UnityObj.Alive(hud) ? new EActionType[0] : R.Get<EActionType[]>(hud, "mlActions") ?? new EActionType[0];
            }
        }

        public static GameObject[] ActionButtons
        {
            get
            {
                CUIScreen hud = Hud;
                return !UnityObj.Alive(hud) ? new GameObject[0] : R.Get<GameObject[]>(hud, "mpButtons") ?? new GameObject[0];
            }
        }

        /// <summary>
        /// The spoken name of a choice. The game gives one button text to several choices ("Next" to eight of them,
        /// "Use Item" and "Roll" to five) and some of its texts do not say what happens; for those the mod has a name of
        /// its own (choice_AT_...), and where one choice does different things, the name of what it does now
        /// (choice_AT_..._trap and so on). The others keep the game's button text.
        /// The keys start with "choice" so the language files list each name with the other board texts, next to its explanation.
        /// </summary>
        public static string ActionName(EActionType a)
        {
            int i = (int)a;
            if (i < 0 || i >= CGameManager.mActionNameLookup.Length) return a.ToString();
            string variant = ActionVariant(a);
            // "action_AT_Ranged = Fire" in the player's strings.txt renames a choice; the mod itself has no such texts.
            string own = (variant != null ? Loc.TryGet("choice_" + a + "_" + variant) : null) ?? Loc.TryGet("action_" + a) ?? Loc.TryGet("choice_" + a);
            if (own != null) return own;
            string game = Text(CGameManager.mActionNameLookup[i]);
            // A button text missing from the game's table (AT_StatEnd's is): the choice's own name, not silence.
            return game.Length > 0 ? game : TextUtil.FromObjectName(a.ToString().Substring(3));
        }

        /// <summary>Which of its meanings a choice has now, for the choices that do different things; null for the usual one.</summary>
        private static string ActionVariant(EActionType a)
        {
            if (!InGame) return null;
            CGame g = Game;
            switch (a)
            {
                case EActionType.AT_Continue:
                    // After a draw or a wound: going on means not taking the Lucky Shot.
                    if (g.meGameState == EGameState.GS_ResponceLucky) return "lucky";
                    // On a trap it means facing the trap (the game asks the card being fought, as here).
                    StatsCardBase c = g.mpCurrentCombat ?? g.mpCurrentCard;
                    return c != null && c.Class == "Trap" ? "trap" : null;
                case EActionType.AT_InitEnd:
                    // Out of the building after escaping it: the same button takes you back in.
                    return g.meGameState == EGameState.GS_ExitBuilding || g.meGameState == EGameState.GS_EnterBuilding ? "return" : null;
                case EActionType.AT_RollEnd:
                    // The first press of a new game starts character creation; later ones go on to the next roll.
                    return g.meGameState == EGameState.GS_Initialise ? "start" : null;
                default:
                    return null;
            }
        }

        /// <summary>True while a scene is loading or screens are fading.</summary>
        public static bool Transitioning => UnityObj.Shown(CUIManager.mpAlpha);
    }
}
