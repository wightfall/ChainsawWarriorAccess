using System.Collections.Generic;
using CWAccess.Game;
using CWAccess.Screens;
using UnityEngine;

namespace CWAccess.Nav
{
    /// <summary>Finds out every frame which screen or dialog is on top and gives it the keyboard.</summary>
    internal static class ScreenTracker
    {
        /// <summary>Most screens remembered. Each scene the game loads makes its screens anew, so the cache fills up over a long session.</summary>
        public const int CacheSize = 64;

        private static readonly Dictionary<string, ScreenContext> cache = new Dictionary<string, ScreenContext>();

        // The screen of the last frame and its context: most frames the screen has not changed.
        private static CGameScreen lastScreen;
        private static ScreenContext lastContext;

        public static void Tick()
        {
            if (InfoPanel.Current != null)
            {
                if (Navigator.Context != InfoPanel.Current) Navigator.SetContext(InfoPanel.Current, announce: false);
                return;
            }
            ScreenContext want = Detect();
            if (want == null) return;
            if (Navigator.Context == null || Navigator.Context.Id != want.Id) Navigator.SetContext(want, announce: true);
        }

        /// <summary>Re-evaluate now.</summary>
        public static void ForceRefresh(bool announce)
        {
            ScreenContext want = Detect();
            if (want != null) Navigator.SetContext(want, announce);
        }

        /// <summary>The screen or question box on top now (lists aside), or null while there is none.</summary>
        internal static ScreenContext Detect()
        {
            if (G.IsOverlayActive("Confirm"))
            {
                GameObject c = CUIManager.GetOverlay("Confirm");
                return Get("confirm" + UnityObj.Id(c), () => new ConfirmDialog(c));
            }
            CGameScreen cur = G.CurrentScreen;
            if (!UnityObj.Alive(UnityObj.GameObjectOf(cur))) return null;
            if (ReferenceEquals(cur, lastScreen) && lastContext != null) return lastContext;
            lastContext = ForScreen(cur);
            lastScreen = cur;
            return lastContext;
        }

        /// <summary>The context of a game screen (the same one each time); null for a missing screen.</summary>
        internal static ScreenContext ForScreen(CGameScreen cur)
        {
            GameObject root = UnityObj.GameObjectOf(cur);
            if (!UnityObj.Alive(root)) return null;
            string name = G.CurrentScreenName ?? UnityObj.Name(root);
            string key = name + UnityObj.Id(root);
            switch (name)
            {
                case "Game":
                    return Get(key, () => new Board(root));
                case "Equipment":
                    return Get(key, () => new EquipmentBuyScreen(root));
                case "EquipmentSelection":
                    return Get(key, () => new EquipmentPickScreen(root));
                case "CardSelect":
                    return Get(key, () => new CardPickScreen(root));
                case "EndGame":
                    return Get(key, () => new EndGameScreen(root));
                case "Achievement":
                    return Get(key, () => new AchievementScreen(root));
                case "MotionComic":
                    return Get(key, () => new MotionComicScreen(root));
                case "LoadScreen":
                    return Get(key, () => new LoadSaveScreen(root));
                case "Options":
                    return Get(key, () => new OptionsScreen(root));
                case "SteamError":
                    return Get(key, () => new SteamErrorScreen(root));
                default:
                    return Get(key, () => new GenericScreen(name, root));
            }
        }

        /// <summary>Tests: forget every screen seen.</summary>
        internal static void ResetForTests()
        {
            cache.Clear();
            lastScreen = null;
            lastContext = null;
        }

        /// <summary>The context of a screen: the same one every time the same screen object is shown, so it keeps its state.</summary>
        internal static ScreenContext Get(string key, System.Func<ScreenContext> make)
        {
            if (!cache.TryGetValue(key, out ScreenContext ctx))
            {
                if (cache.Count >= CacheSize) Forget();
                ctx = make();
                cache[key] = ctx;
            }
            return ctx;
        }

        /// <summary>Tests: how many screens are remembered.</summary>
        internal static int CachedCount => cache.Count;

        /// <summary>
        /// The cache is full: forget every screen except the one in use and the one under the lists, which would
        /// otherwise lose their state (the board's last game state, for one) in the middle of a game.
        /// </summary>
        private static void Forget()
        {
            var keep = new List<KeyValuePair<string, ScreenContext>>();
            foreach (KeyValuePair<string, ScreenContext> kv in cache)
            {
                if (ReferenceEquals(kv.Value, Navigator.Context) || ReferenceEquals(kv.Value, lastContext)) keep.Add(kv);
            }
            cache.Clear();
            foreach (KeyValuePair<string, ScreenContext> kv in keep) cache[kv.Key] = kv.Value;
            if (!cache.ContainsValue(lastContext))
            {
                lastScreen = null;
                lastContext = null;
            }
        }
    }
}
