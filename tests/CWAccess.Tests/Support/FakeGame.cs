using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace CWAccess.Tests
{
    /// <summary>
    /// A game for tests. The game's own data (the game, the player, cards, equipment, achievements) are plain classes
    /// that need no engine; the static fields the mod reads them from are set here, and Clear empties every one.
    /// Screens, overlays and buttons are FakeUnity objects.
    /// </summary>
    internal static class FakeGame
    {
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>A game in progress (G.InGame) with a fresh player, an empty text table and no screens.</summary>
        public static CGame Start()
        {
            Clear();
            SetStatic(typeof(CUIManager), "mGameScreens", new Dictionary<string, GameObject>());
            SetStatic(typeof(CUIManager), "mGameOverlays", new Dictionary<string, GameObject>());
            FakeGameTable.Set(new Dictionary<string, string>());
            var game = new CGame { mpPlayer = new PlayerStats() };
            CGameManager.mpGame = game;
            return game;
        }

        /// <summary>Texts of the game's table: key, English, key, English...</summary>
        public static void Texts(params string[] pairs)
        {
            Dictionary<string, string> table = FakeGameTable.Current;
            if (table == null) FakeGameTable.Set(table = new Dictionary<string, string>());
            for (int i = 0; i + 1 < pairs.Length; i += 2) table[pairs[i]] = pairs[i + 1];
        }

        /// <summary>
        /// The game board's controls with up to four choices, one per button ("Button_Action1"...), as CUIScreen keeps
        /// them; the equipment button is there but greyed out, as the game starts it.
        /// </summary>
        public static CUIScreen Hud(FakeUnity unity, params EActionType[] actions)
        {
            GameObject screen = unity.Object("Game");
            CUIScreen hud = unity.Add<CUIScreen>(screen);
            var all = new EActionType[4];
            var buttons = new GameObject[4];
            for (int i = 0; i < 4; i++)
            {
                all[i] = i < actions.Length ? actions[i] : EActionType.AT_None;
                buttons[i] = unity.Object("Button_Action" + (i + 1), screen);
            }
            SetField(hud, "mlActions", all);
            SetField(hud, "mpButtons", buttons);
            hud.mpEquipmentScreenButton = unity.Object("Button_Equipment", screen);
            unity.Grey(hud.mpEquipmentScreenButton);
            CGameManager.mpGame.mpUIScreen = hud;
            return hud;
        }

        /// <summary>The choices of the board changed (the buttons stay).</summary>
        public static void Actions(CUIScreen hud, params EActionType[] actions)
        {
            var all = new EActionType[4];
            for (int i = 0; i < 4; i++) all[i] = i < actions.Length ? actions[i] : EActionType.AT_None;
            SetField(hud, "mlActions", all);
        }

        /// <summary>The board's buttons in order (one per choice).</summary>
        public static GameObject[] Buttons(CUIScreen hud)
        {
            return (GameObject[])typeof(CUIScreen).GetField("mpButtons", Instance).GetValue(hud);
        }

        /// <summary>The screen the game shows now, registered under its name as CUIManager does.</summary>
        public static CGameScreen Screen(FakeUnity unity, string name)
        {
            GameObject go = unity.Object(name);
            CGameScreen screen = unity.Add<CGameScreen>(go);
            Screens()[name] = go;
            SetStatic(typeof(CUIManager), "mpCurrentScreen", screen);
            return screen;
        }

        /// <summary>A dialog over the screen ("Confirm", "MessageBox"...); open puts it among the overlays shown now.</summary>
        public static GameObject Overlay(FakeUnity unity, string name, bool open = true)
        {
            GameObject go = unity.Object(name);
            Overlays()[name] = go;
            if (open) OpenOverlays().Add(go);
            return go;
        }

        /// <summary>The kinds of equipment the game knows (StatsEquipmentType: Code, Name, Cost...).</summary>
        public static void Equipment(params StatsEquipmentType[] types)
        {
            SetStatic(typeof(CStatsManager), "mpEquipmentData", new EquipmentData
            {
                Objects = new List<StatsObject>(),
                Weapons = new List<StatsWeapon>(),
                EquipmentTypes = new List<StatsEquipmentType>(types),
            });
        }

        /// <summary>The game's own list of achievements.</summary>
        public static void Achievements(params Achievement[] list)
        {
            SetStatic(typeof(CStatsManager), "mpAchievementData", new AchievementData { Achievements = new List<Achievement>(list) });
        }

        /// <summary>No game, no screens, no overlays, no game data, no text table.</summary>
        public static void Clear()
        {
            CGameManager.mpGame = null;
            SetStatic(typeof(CUIManager), "mGameScreens", null);
            SetStatic(typeof(CUIManager), "mGameOverlays", null);
            SetStatic(typeof(CUIManager), "mpCurrentScreen", null);
            OpenOverlays().Clear();
            CUIManager.mpAlpha = null;
            SetStatic(typeof(CStatsManager), "mpEquipmentData", null);
            SetStatic(typeof(CStatsManager), "mpAchievementData", null);
            FakeGameTable.Set(null);
        }

        public static void SetField(object target, string name, object value)
        {
            FieldInfo f = target.GetType().GetField(name, Instance) ?? throw new MissingFieldException(target.GetType().Name, name);
            f.SetValue(target, value);
        }

        private static Dictionary<string, GameObject> Screens()
        {
            return (Dictionary<string, GameObject>)GetStatic(typeof(CUIManager), "mGameScreens") ?? throw new System.InvalidOperationException("Call FakeGame.Start first");
        }

        private static Dictionary<string, GameObject> Overlays()
        {
            return (Dictionary<string, GameObject>)GetStatic(typeof(CUIManager), "mGameOverlays") ?? throw new System.InvalidOperationException("Call FakeGame.Start first");
        }

        private static List<GameObject> OpenOverlays()
        {
            return (List<GameObject>)GetStatic(typeof(CUIManager), "mlCurrentOverlays");
        }

        private static object GetStatic(System.Type type, string name)
        {
            return type.GetField(name, Static).GetValue(null);
        }

        private static void SetStatic(System.Type type, string name, object value)
        {
            FieldInfo f = type.GetField(name, Static) ?? throw new System.MissingFieldException(type.Name, name);
            f.SetValue(null, value);
        }
    }
}
