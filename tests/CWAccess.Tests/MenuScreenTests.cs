using System.Collections.Generic;
using System.Linq;
using CWAccess.Audio;
using CWAccess.Nav;
using CWAccess.Patches;
using CWAccess.Screens;
using UnityEngine;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>The game's menus, its question box, the options, the comic, saving and loading, and the end screen.</summary>
    public class MenuScreenTests : ModTest
    {
        /// <summary>A menu with fixed items, as the scan of the game's screen would give them.</summary>
        private sealed class FixedMenu : GenericScreen
        {
            private readonly string[] keys;

            public FixedMenu(string name, GameObject root, params string[] keys) : base(name, root)
            {
                this.keys = keys;
            }

            public override List<NavItem> Build()
            {
                return keys.Select(k => NavItem.Button(k, () => k, () => { })).ToList();
            }
        }

        private static UILabel Label(FakeUnity unity, GameObject go, string text)
        {
            UILabel l = unity.Add<UILabel>(go);
            FakeGame.SetField(l, "mText", text);
            SetColour(l, new Color(1f, 1f, 1f, 1f));
            return l;
        }

        /// <summary>A label's colour, kept by its base class.</summary>
        private static void SetColour(UILabel l, Color c)
        {
            typeof(UIWidget).GetField("mColor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(l, c);
        }

        /// <summary>Each menu page is told apart by its name and its object, and is titled in the mod's words.</summary>
        [Fact]
        public void AMenuIsKnownByItsNameAndObjectAndTitledByTheMod()
        {
            GameObject root = Unity.Object("MainMenuScreen");
            var menu = new GenericScreen("MainMenu", root);
            Assert.Equal("screen:MainMenu:" + UnityObj.Id(root), menu.Id);
            Assert.Equal(Loc.Get("screen_MainMenu"), menu.Title());
            Assert.Equal("Some Page", new GenericScreen("SomePage", root).Title());
        }

        /// <summary>Escape presses the screen's Back button while it can be pressed, and F1 says so only then.</summary>
        [Fact]
        public void EscapePressesBackOnlyWhileItCanBePressed()
        {
            GameObject root = Unity.Object("AboutScreen");
            GameObject back = Unity.Object("Button_Back", Unity.Object("Anchor", root));
            var about = new GenericScreen("About", root);
            Assert.Equal(Loc.Get("keys_back"), about.BackHelp());
            Assert.True(about.Back());
            Assert.Same(back, Unity.Clicked.Single());
            Unity.Grey(back);
            Assert.False(about.Back());
            Assert.Null(about.BackHelp());
        }

        /// <summary>In the comic Escape skips it, and F1 says that.</summary>
        [Fact]
        public void EscapeInTheComicSkipsIt()
        {
            GameObject root = Unity.Object("MotionComicScreen");
            GameObject skip = Unity.Object("Button_SkipComic", root);
            Unity.Object("Button_Back", root);
            var comic = new GenericScreen("MotionComic", root);
            Assert.Equal(Loc.Get("keys_back_skip"), comic.BackHelp());
            comic.Back();
            Assert.Same(skip, Unity.Clicked.Single());
        }

        /// <summary>The question box reads its question, starts on No, and Escape answers No.</summary>
        [Fact]
        public void TheQuestionBoxStartsOnNoAndEscapeAnswersNo()
        {
            GameObject root = Unity.Object("ConfirmOverlay");
            CConfirmOverlay overlay = Unity.Add<CConfirmOverlay>(root);
            FakeGame.SetField(overlay, "mpText", Label(Unity, Unity.Object("Text_Overwrite", root), "Overwrite existing saved game?"));
            GameObject no = Unity.Object("Button_No", root);
            GameObject yes = Unity.Object("Button_Yes", root);
            var box = new ConfirmDialog(root);
            Assert.Equal("Overwrite existing saved game?", box.Intro());
            var items = new List<NavItem>
            {
                NavItem.Label("question", box.Intro),
                new NavItem { Key = "yes", Go = yes, Activate = () => { } },
                new NavItem { Key = "no", Go = no, Activate = () => { } },
            };
            Assert.Equal(2, box.InitialFocus(items));
            Assert.Equal(Loc.Get("keys_back_no"), box.BackHelp());
            box.Back();
            Assert.Same(no, Unity.Clicked.Single());
        }

        /// <summary>When the question box closes, the screen under it comes back on the button that opened it.</summary>
        [Fact]
        public void AfterTheQuestionTheMenuComesBackOnTheSameButton()
        {
            FakeGame.Start();
            CGameScreen current = FakeGame.Screen(Unity, "MainMenu");
            GameObject root = UnityObj.GameObjectOf(current);
            var menu = (FixedMenu)ScreenTracker.Get("MainMenu" + UnityObj.Id(root), () => new FixedMenu("MainMenu", root, "new", "load", "quit"));
            Navigator.SetContext(menu, announce: false);
            Navigator.FocusKey("quit", speak: false);
            var box = new ConfirmDialog(Unity.Object("ConfirmOverlay"));
            // What the navigator does when the box opens over the menu and closes again.
            menu.OnLeave();
            box.OnEnter();
            box.OnLeave();
            Navigator.SetContext(menu, announce: false);
            Assert.Equal("quit", Navigator.Focused.Key);
            // Next time the menu opens in the usual way.
            Navigator.SetContext(null, announce: false);
            Navigator.SetContext(menu, announce: false);
            Assert.Equal("new", Navigator.Focused.Key);
        }

        /// <summary>A button the answer removed is not looked for: the screen starts where it always does.</summary>
        [Fact]
        public void AButtonGoneAfterTheQuestionIsNotLookedFor()
        {
            FakeGame.Start();
            GameObject root = UnityObj.GameObjectOf(FakeGame.Screen(Unity, "Pause"));
            var before = new FixedMenu("Pause", root, "save", "reveal");
            var after = new FixedMenu("Pause", root, "save", "other");
            Navigator.SetContext(before, announce: false);
            Navigator.FocusKey("reveal", speak: false);
            before.OnLeave();
            before.BackFromQuestion();
            before.OnEnter();
            Assert.Equal(0, before.InitialFocus(after.Build()));
        }

        /// <summary>The volume is said as the screen shows it, rounded down like the game does.</summary>
        [Fact]
        public void TheVolumeIsSaidAsTheScreenShowsIt()
        {
            Assert.Equal("54", OptionsScreen.VolumeText("54", 0.549f));
            Assert.Equal("54", OptionsScreen.VolumeText(string.Empty, 0.549f));
            Assert.Equal("54", OptionsScreen.VolumeText(null, 0.5468f));
            Assert.Equal("100", OptionsScreen.VolumeText(null, 1f));
            Assert.Equal("0", OptionsScreen.VolumeText(null, 0f));
        }

        /// <summary>Left and Right move the volume to the next multiple of 5 that the screen shows.</summary>
        [Fact]
        public void TheVolumeMovesInStepsOfFiveThatTheScreenShows()
        {
            Assert.Equal("55", OptionsScreen.VolumeText(null, OptionsScreen.NextVolume(0.549f, 1, 0)));
            Assert.Equal("50", OptionsScreen.VolumeText(null, OptionsScreen.NextVolume(0.549f, -1, 0)));
            Assert.Equal("60", OptionsScreen.VolumeText(null, OptionsScreen.NextVolume(0.555f, 1, 0)));
            float v = 0f;
            for (int i = 0; i < 20; i++)
            {
                v = OptionsScreen.NextVolume(v, 1, 0);
                Assert.Equal(((i + 1) * 5).ToString(), OptionsScreen.VolumeText(null, v));
            }
            Assert.Equal(1f, OptionsScreen.NextVolume(1f, 1, 0));
            Assert.Equal(0f, OptionsScreen.NextVolume(0.03f, -1, 0));
            // A slider with steps of its own moves one of them.
            Assert.Equal(0.6f, OptionsScreen.NextVolume(0.5f, 1, 11), 3);
        }

        /// <summary>The comic's scenes are known from the game's names for them.</summary>
        [Fact]
        public void TheComicScenesAreReadFromTheirNames()
        {
            Assert.Equal(1, MotionComicScreen.SceneNumber("Scene 01"));
            Assert.Equal(4, MotionComicScreen.SceneNumber("Scene 04"));
            Assert.Equal(1, MotionComicScreen.SceneNumber(null));
            Assert.Equal(1, MotionComicScreen.SceneNumber("Scene 09"));
        }

        /// <summary>With the comic descriptions off, the comic does not promise descriptions.</summary>
        [Fact]
        public void TheComicIntroMatchesTheDescriptionSetting()
        {
            Assert.StartsWith(Loc.Get("comic_intro"), MotionComicScreen.IntroText(true, 3));
            Assert.Contains(Loc.Get("comic_scene_3").Substring(0, 20), MotionComicScreen.IntroText(true, 3));
            Assert.Equal(Loc.Get("comic_intro_plain"), MotionComicScreen.IntroText(false, 3));
            Assert.DoesNotContain("described here", MotionComicScreen.IntroText(false, 1));
        }

        /// <summary>After the last scene the comic says how to start the game, not that another scene is waiting.</summary>
        [Fact]
        public void AfterTheLastSceneTheGameStartsNext()
        {
            Assert.Equal(Loc.Get("comic_scene_done", 2), MotionComicScreen.DoneText(2));
            Assert.Equal(Loc.Get("comic_last_done"), MotionComicScreen.DoneText(5));
        }

        /// <summary>Slots are numbered from their buttons; loading an empty slot is said, other presses need no words.</summary>
        [Fact]
        public void LoadingAnEmptySlotIsSaid()
        {
            Assert.Equal(2, LoadSaveScreen.SlotOf("Button_Save_02"));
            Assert.Equal(0, LoadSaveScreen.SlotOf("Button_Back"));
            Assert.Equal(0, LoadSaveScreen.SlotOf(null));
            Assert.Equal(Loc.Get("load_empty", 3), LoadSaveScreen.AfterPress(true, false, 3));
            Assert.Null(LoadSaveScreen.AfterPress(true, true, 3));
            Assert.Null(LoadSaveScreen.AfterPress(false, false, 3));
        }

        /// <summary>A save says its slot and whether an old save was replaced.</summary>
        [Fact]
        public void ASaveSaysItsSlotAndWhetherItReplacedOne()
        {
            Assert.Equal(Loc.Get("save_done", 1), SaveLoad.Saved(1, false));
            Assert.Equal(Loc.Get("save_replaced", 2), SaveLoad.Saved(2, true));
        }

        /// <summary>A load that never finished (an unreadable save) is said once, with the Unavailable cue.</summary>
        [Fact]
        public void AFailedLoadIsSaidOnce()
        {
            SaveLoad.CheckLoad();
            Assert.Empty(Spoken);
            SaveLoad.LoadPending = 2;
            SaveLoad.CheckLoad();
            SaveLoad.CheckLoad();
            Assert.Equal(new[] { Loc.Get("load_failed", 2) }, Spoken);
            Assert.Equal(Cue.Unavailable, Cues.Single());
        }

        /// <summary>The final score is said with what changed it, only when it differs from the one on screen.</summary>
        [Fact]
        public void TheFinalScoreIsExplainedWhenItDiffers()
        {
            Assert.Null(EndScore.Describe(null));
            Assert.Null(EndScore.Describe(new EndScore.Result { Shown = 50, Final = 50 }));
            string said = EndScore.Describe(new EndScore.Result { Shown = 120, Final = 85, Time = 0, Wounds = 30, Venom = 5 });
            Assert.Equal(Loc.Get("end_score_final", 85, 120, Loc.Get("end_score_wounds", 30) + ", " + Loc.Get("end_score_venom", 5)), said);
            string zero = EndScore.Describe(new EndScore.Result { Shown = 10, Final = 0, Wounds = 40 });
            Assert.EndsWith(Loc.Get("end_score_zero"), zero);
            // The end screen takes a result only for the score it shows.
            Assert.True(EndGameScreen.ShowsScore("Score: 120", 120));
            Assert.False(EndGameScreen.ShowsScore("Score: 150", 5));
            Assert.False(EndGameScreen.ShowsScore(null, 0));
        }

        /// <summary>A screen that is missing, hidden or destroyed has nothing to list.</summary>
        [Fact]
        public void AScreenThatIsNotShownHasNoItems()
        {
            GameObject hidden = Unity.Object("Options");
            GameObject gone = Unity.Object("Help");
            Unity.Hide(hidden);
            Unity.Destroy(gone);
            Assert.Empty(UIScan.Scan(null));
            Assert.Empty(UIScan.Scan(hidden));
            Assert.Empty(UIScan.Scan(gone));
        }

        /// <summary>Buttons without a caption get the mod's name; texts that are only punctuation are left out.</summary>
        [Fact]
        public void ControlsAndTextsAreNamedAndPlaceholdersLeftOut()
        {
            Assert.Equal(Loc.Get("obj_Button_Twitter"), UIScan.Fallback(string.Empty, Unity.Object("Button_Twitter")));
            Assert.Contains("web page", Loc.Get("obj_Button_Facebook"));
            Assert.Equal("Continue", UIScan.Fallback("Continue", Unity.Object("Button_Continue")));
            Assert.Equal("New Game", UIScan.Fallback(null, Unity.Object("Button_NewGame")));
            Assert.True(UIScan.IsNoise("-"));
            Assert.True(UIScan.IsNoise("New Label"));
            Assert.False(UIScan.IsNoise("5"));
        }

        /// <summary>Only texts a sighted player can read are listed: not hidden ones, nor see-through ones.</summary>
        [Fact]
        public void HiddenAndSeeThroughTextsAreNotVisible()
        {
            GameObject panel = Unity.Object("Panel");
            UILabel shown = Label(Unity, Unity.Object("Text_A", panel), "A");
            UILabel clear = Label(Unity, Unity.Object("Text_B", panel), "B");
            SetColour(clear, new Color(1f, 1f, 1f, 0f));
            Assert.True(UIScan.Visible(shown));
            Assert.False(UIScan.Visible(clear));
            Assert.False(UIScan.Visible(null));
            Unity.Hide(panel);
            Assert.False(UIScan.Visible(shown));
        }
    }
}
