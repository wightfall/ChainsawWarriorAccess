using System.Collections.Generic;
using System.Runtime.CompilerServices;
using AurochDigital;
using CWAccess.Game;
using CWAccess.Nav;
using CWAccess.Patches;
using CWAccess.Speech;
using UnityEngine;

namespace CWAccess.Screens
{
    /// <summary>
    /// Game finished (won or lost): the outcome and the score are read right away, and the final score when it differs from the one
    /// shown (the game shows the score before its last changes).
    /// </summary>
    internal sealed class EndGameScreen : GenericScreen
    {
        private readonly CEndScreen screen;
        private EndScore.Result result;

        public EndGameScreen(GameObject root) : base("EndGame", root)
        {
            screen = UnityObj.Get<CEndScreen>(root);
            backButtons = new string[0];
        }

        public override void OnEnter()
        {
            base.OnEnter();
            EndScore.Result r = EndScore.Take();
            // Only the result of the game whose score the screen shows (the debug command shows the screen without one).
            if (r != null && ShowsScore(G.LabelText(UnityObj.Alive(screen) ? screen.mpPlayerScore : null), r.Shown)) result = r;
        }

        /// <summary>Whether the score text on screen ("Score: 120") shows exactly this number.</summary>
        internal static bool ShowsScore(string text, int score)
        {
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text ?? string.Empty, "[0-9]+"))
            {
                if (m.Value == score.ToString()) return true;
            }
            return false;
        }

        /// <summary>The final score and why it differs from the one shown; null when they are the same.</summary>
        private string FinalScore()
        {
            return EndScore.Describe(result);
        }

        public override string Intro()
        {
            if (!UnityObj.Alive(screen)) return null;
            return TextUtil.Join(G.LabelText(screen.mpGameOutcomeText), G.LabelText(screen.mpPlayerScore), FinalScore(),
                UnityObj.Shown(screen.mpCompetition)
                    ? TextUtil.Join(G.LabelText(screen.mpCompetitionTitle), G.LabelText(screen.mpCompetitionDesc), G.LabelText(screen.mpCompetitionScore))
                    : null);
        }

        public override List<NavItem> Build()
        {
            List<NavItem> items = base.Build();
            if (FinalScore() != null)
            {
                int score = UnityObj.Alive(screen) ? items.FindIndex(x => x != null && UnityObj.Same(x.Go, UnityObj.GameObjectOf(screen.mpPlayerScore))) : -1;
                items.Insert(score >= 0 ? score + 1 : 0, NavItem.Label("finalscore", FinalScore));
            }
            return items;
        }

        public override int InitialFocus(List<NavItem> items)
        {
            int i = IndexOfObject(items, "Button_MainMenu");
            return i >= 0 ? i : base.InitialFocus(items);
        }
    }

    /// <summary>Achievements with their locked / unlocked state (the game shows it only as a picture).</summary>
    internal sealed class AchievementScreen : GenericScreen
    {
        private readonly CAchievementScreen screen;

        /// <summary>The Steam achievements, read once each time the screen opens.</summary>
        private List<KeyValuePair<string, bool>> steam;

        public override void OnEnter()
        {
            steam = null;
            base.OnEnter();
        }

        public AchievementScreen(GameObject root) : base("Achievement", root)
        {
            screen = UnityObj.Get<CAchievementScreen>(root);
            options.Skip = go => IsInAchievement(go);
        }

        private bool IsInAchievement(GameObject go)
        {
            if (screen == null || screen.mpAchievements == null) return false;
            for (Transform t = go.transform; t != null; t = t.parent)
            {
                if (screen.mpAchievements.Contains(t.gameObject)) return true;
            }
            return false;
        }

        public override List<NavItem> Build()
        {
            List<NavItem> items = base.Build();
            if (screen == null || screen.mpAchievements == null) return items;
            var list = new List<NavItem>();
            foreach (GameObject a in screen.mpAchievements)
            {
                if (a == null) continue;
                GameObject go = a;
                list.Add(new NavItem
                {
                    Key = "ach" + go.GetInstanceID(),
                    Go = go,
                    Position = UIScan.ScreenPos(go.transform),
                    Text = () => Describe(go),
                });
            }
            items.AddRange(list);
            UIScan.SortReadingOrder(items);
            // Page Up / Page Down: past the achievements to the buttons and back.
            foreach (NavItem item in items) item.Group = item.Key != null && item.Key.StartsWith("ach") ? "achievements" : "screen";
            // The Steam achievements, which the game shows only in Steam's overlay, before the Back button.
            if (steam == null) steam = Patches.Achievements.SteamList();
            if (steam.Count > 0)
            {
                var more = new List<NavItem>();
                int unlocked = steam.FindAll(x => x.Value).Count, total = steam.Count;
                more.Add(new NavItem { Key = "steamhead", Group = "steam", Text = () => Loc.Get("steam_achievements", unlocked, total) });
                for (int i = 0; i < steam.Count; i++)
                {
                    string text = steam[i].Key;
                    more.Add(new NavItem { Key = "steam" + i, Group = "steam", Text = () => text });
                }
                int back = items.FindIndex(x => x.Go != null && x.Go.name == "Button_Back");
                items.InsertRange(back >= 0 ? back : items.Count, more);
            }
            return items;
        }

        private static string Describe(GameObject go)
        {
            string title = Label(go, "Text_Achievement_Title");
            string desc = Label(go, "Text_Achievement_Description");
            string state = string.Empty;
            Transform img = go.transform.FindChild("Image_Achievement");
            UISprite sprite = img != null ? img.GetComponent<UISprite>() : null;
            if (sprite != null)
            {
                foreach (Achievement a in CStatsManager.Achievements)
                {
                    if (sprite.spriteName == a.ImageComplete)
                    {
                        state = Loc.Get("ach_unlocked");
                        break;
                    }
                    if (sprite.spriteName == a.Image) state = Loc.Get("ach_locked");
                }
            }
            return TextUtil.Join(title, state, desc);
        }

        private static string Label(GameObject go, string child)
        {
            Transform t = go.transform.FindChild(child);
            return t != null ? G.LabelText(t.GetComponent<UILabel>()) : string.Empty;
        }
    }

    /// <summary>
    /// The intro comic. Its pictures and speech bubbles are images, so the mod describes each scene (all captions and
    /// dialogue included) when it starts, lists the description as the first item, and says when a scene has finished.
    /// </summary>
    internal sealed class MotionComicScreen : GenericScreen
    {
        private bool nextWasShown;
        private float shownSince = -1f;
        private string playing;

        public MotionComicScreen(GameObject root) : base("MotionComic", root)
        {
        }

        /// <summary>"Scene 01" ... "Scene 05": the scene the game plays now.</summary>
        private string SceneName => R.Get<string>(UnityObj.Get<CMotionGraphicScreen>(root), "mpCurrentScene") ?? "Scene 01";

        /// <summary>The number of a scene of the game's comic ("Scene 03" is 3); 1 for anything else.</summary>
        internal static int SceneNumber(string scene)
        {
            int n;
            if (string.IsNullOrEmpty(scene) || scene.Length < 2) return 1;
            return int.TryParse(scene.Substring(scene.Length - 2), out n) && n >= 1 && n <= 5 ? n : 1;
        }

        /// <summary>What is said when the comic opens: how it works, and the scene playing when descriptions are on.</summary>
        internal static string IntroText(bool describe, int scene)
        {
            return describe ? TextUtil.Join(Loc.Get("comic_intro"), Loc.Get("comic_scene_" + scene)) : Loc.Get("comic_intro_plain");
        }

        /// <summary>What is said when a scene has finished: the next one is waiting, or after the last the game.</summary>
        internal static string DoneText(int scene)
        {
            return scene >= 5 ? Loc.Get("comic_last_done") : Loc.Get("comic_scene_done", scene);
        }

        public override void OnEnter()
        {
            base.OnEnter();
            // A scene that started while another screen or list was open is not described again.
            playing = SceneName;
        }

        public override string Intro()
        {
            return IntroText(Settings.DescribeComic.Value, SceneNumber(SceneName));
        }

        public override List<NavItem> Build()
        {
            List<NavItem> items = base.Build();
            items.Insert(0, NavItem.Label("description", () =>
            {
                int n = SceneNumber(SceneName);
                return Loc.Get("comic_scene_title", n, Loc.Get("comic_scene_" + n));
            }));
            return items;
        }

        public override int InitialFocus(List<NavItem> items)
        {
            return items.Count > 1 ? 1 : 0;
        }

        public override void Tick()
        {
            // A new scene started (the player pressed Next): describe it.
            string now = SceneName;
            if (playing != null && now != playing)
            {
                playing = now;
                if (Settings.DescribeComic.Value) Speaker.Queue(Loc.Get("comic_scene_" + SceneNumber(now)));
            }
            GameObject next = UnityObj.FindChild(root, "Button_NextScene");
            bool active = UnityObj.Shown(next);
            // The button flickers on for a frame before a scene starts; only count it when it stays.
            if (!active) shownSince = -1f;
            else if (shownSince < 0f) shownSince = Clock.Now;
            bool shown = active && Clock.Now - shownSince > 0.6f;
            if (shown && !nextWasShown)
            {
                Navigator.Rebuild();
                Navigator.FocusKey("ctl:" + UnityObj.Id(next), speak: false);
                Speaker.Queue(DoneText(SceneNumber(now)));
            }
            nextWasShown = shown;
        }
    }

    /// <summary>Load / save slots: the title says which of the two it is; an empty slot that cannot be loaded is said.</summary>
    internal sealed class LoadSaveScreen : GenericScreen
    {
        private readonly CLoadScreen screen;

        public LoadSaveScreen(GameObject root) : base("LoadScreen", root)
        {
            screen = UnityObj.Get<CLoadScreen>(root);
            options.NoTexts = true;
        }

        public override string Title()
        {
            string t = UnityObj.Alive(screen) ? G.LabelText(R.Get<UILabel>(screen, "mpTitle")) : string.Empty;
            return t.Length > 0 ? t : base.Title();
        }

        /// <summary>The slot of a slot button ("Button_Save_02" is 2), or 0.</summary>
        internal static int SlotOf(string objectName)
        {
            int n;
            const string prefix = "Button_Save_0";
            if (objectName == null || !objectName.StartsWith(prefix)) return 0;
            return int.TryParse(objectName.Substring(prefix.Length), out n) ? n : 0;
        }

        /// <summary>What is said after pressing a slot: only loading an empty slot needs words (the game just beeps).</summary>
        internal static string AfterPress(bool loading, bool saveExists, int slot)
        {
            return loading && !saveExists ? Loc.Get("load_empty", slot) : null;
        }

        private bool Loading => UnityObj.Alive(screen) && R.Get<EDataState>(screen, "meState") == EDataState.DS_Load;

        public override List<NavItem> Build()
        {
            List<NavItem> items = base.Build();
            foreach (NavItem item in items)
            {
                int slot = SlotOf(UnityObj.Name(item.Go));
                if (slot == 0) continue;
                System.Func<string> inner = item.Text;
                item.Text = () => Loc.Get("slot", slot, inner());
                System.Action press = item.Activate;
                if (press == null) continue;
                item.Activate = () =>
                {
                    bool loading = Loading;
                    bool exists = !loading || SaveExists(slot);
                    press();
                    string said = AfterPress(loading, exists, slot);
                    if (said == null) return;
                    Audio.CuePlayer.Play(Audio.Cue.Unavailable);
                    Speaker.Say(said);
                };
            }
            return items;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool SaveExists(int slot)
        {
            return CSaveManager.SaveExists(slot);
        }
    }

    /// <summary>
    /// Shown when the game cannot reach Steam. The game's screen has only its message and no buttons, so the mod says
    /// what to do and adds a button that closes the game.
    /// </summary>
    internal sealed class SteamErrorScreen : GenericScreen
    {
        public SteamErrorScreen(GameObject root) : base("SteamError", root)
        {
        }

        public override List<NavItem> Build()
        {
            List<NavItem> items = base.Build();
            items.Add(NavItem.Label("steamhint", () => Loc.Get("screen_SteamError_hint")));
            items.Add(NavItem.Button("quit", () => Loc.Role("role_button", Loc.Get("screen_SteamError_quit")), Quit));
            return items;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Quit()
        {
            Application.Quit();
        }
    }
}
