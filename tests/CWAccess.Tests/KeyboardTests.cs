using System;
using System.Collections.Generic;
using CWAccess.Audio;
using CWAccess.Nav;
using CWAccess.Patches;
using CWAccess.Speech;
using UnityEngine;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// What each key does wherever the player is: the keys that work everywhere (F1, Shift+F1, F2, F5, F12,
    /// Ctrl+Shift+D), moving and pressing in a list, going back, jumping by letter, and holding an arrow.
    /// </summary>
    public class KeyboardTests : ModTest
    {
        /// <summary>A menu of buttons that notes what is done to it. It can have a way back and a key of its own.</summary>
        private sealed class TestMenu : ScreenContext
        {
            private readonly string[] names;
            public readonly List<string> Pressed = new List<string>();
            public readonly List<int> Changes = new List<int>();
            public bool HasBack;
            public int Backs;
            public KeyCode OwnKey = KeyCode.None;
            public readonly List<KeyCode> Taken = new List<KeyCode>();
            public bool ShiftSeen;
            public string[] Help;

            public TestMenu(params string[] names)
            {
                this.names = names;
            }

            public override string Id => "test:menu";

            public override string Title()
            {
                return "Test menu";
            }

            public override List<NavItem> Build()
            {
                var items = new List<NavItem>();
                foreach (string n in names)
                {
                    string name = n;
                    var item = NavItem.Button(name, () => name, () => Pressed.Add(name));
                    if (name == "Options") item.Details = () => "Sound and music";
                    if (name == "Volume") item.Adjust = d => Changes.Add(d);
                    if (name == "Broken") item.Activate = () => throw new InvalidOperationException("the button is gone");
                    items.Add(item);
                }
                return items;
            }

            public override bool HandleKey(KeyCode key, bool shift, bool ctrl)
            {
                if (key != OwnKey) return false;
                Taken.Add(AccessController.CurrentKey);
                ShiftSeen = AccessController.CurrentShift;
                return true;
            }

            public override bool Back()
            {
                if (!HasBack) return false;
                Backs++;
                return true;
            }

            public override List<string> HelpLines(IList<NavItem> items)
            {
                return Help != null ? new List<string>(Help) : base.HelpLines(items);
            }
        }

        /// <summary>A screen reader that is always there and keeps what it was given to say.</summary>
        private sealed class ScreenReader : ISpeechBackend
        {
            public readonly List<string> Heard = new List<string>();

            public string Name => "NVDA";

            public string SpokenName => Loc.Get("speech_backend_nvda");

            public bool IsAvailable()
            {
                return true;
            }

            public bool Speak(string text, bool interrupt)
            {
                Heard.Add(text);
                return true;
            }

            public void Stop()
            {
            }

            public bool Braille(string text)
            {
                return false;
            }

            public void Retry()
            {
            }

            public void Dispose()
            {
            }
        }

        private TestMenu Show(params string[] names)
        {
            var menu = new TestMenu(names);
            Navigator.SetContext(menu);
            TakeSpeech();
            return menu;
        }

        private static void Key(KeyCode key, bool shift = false, bool ctrl = false)
        {
            AccessController.InjectKey(key, shift, ctrl);
        }

        private static string Focused => Navigator.Focused != null ? Navigator.Focused.Key : null;

        /// <summary>F1 says the keys of the screen it is pressed on, and where to hear all of them.</summary>
        [Fact]
        public void F1SaysTheKeysOfTheScreen()
        {
            TestMenu menu = Show("Yes", "No");
            menu.Help = new[] { "Y: answer yes." };
            Key(KeyCode.F1);
            Assert.Equal(TextUtil.Join("Y: answer yes.", Loc.Get("keys_more")), LastSpoken);
        }

        /// <summary>On a menu F1 names every way to move: the arrows, Tab and Shift+Tab, Home and End.</summary>
        [Fact]
        public void OnAMenuF1NamesEveryWayToMove()
        {
            Show("New game", "Load game", "Options", "Quit");
            Key(KeyCode.F1);
            Assert.Contains(Loc.Get("keys_move"), LastSpoken);
            Assert.Contains("Shift+Tab", Loc.Get("keys_move"));
            Assert.Contains("Home and End", Loc.Get("keys_move"));
        }

        /// <summary>Shift+F1 opens the list of every key and sound cue; Shift+F1 again closes it.</summary>
        [Fact]
        public void ShiftF1OpensTheListOfEveryKeyAndClosesItAgain()
        {
            Show("One", "Two");
            Key(KeyCode.F1, shift: true);
            InfoPanel list = InfoPanel.Current;
            Assert.NotNull(list);
            Assert.True(list.IsKeyList);
            Assert.Same(list, Navigator.Context);
            Assert.Equal(KeyHelp.AllKeysItems().Count, Navigator.Items.Count);
            Assert.StartsWith(Loc.Get("panel_all_keys"), LastSpoken);
            TakeSpeech();

            Key(KeyCode.F1, shift: true);
            Assert.Null(InfoPanel.Current);
            Assert.Contains(Cue.PanelClose, Cues);
            Assert.Contains(Loc.Get("panel_closed"), Spoken);
        }

        /// <summary>
        /// F2 opens the mod settings and F2 again closes them. Over the list of keys F2 opens the settings on top of it,
        /// and closing them goes back to that list.
        /// </summary>
        [Fact]
        public void F2OpensTheSettingsAndClosesThemAgain()
        {
            TestMenu menu = Show("One", "Two");
            Key(KeyCode.F2);
            InfoPanel settings = InfoPanel.Current;
            Assert.NotNull(settings);
            Assert.False(settings.IsKeyList);
            Assert.Equal(SettingsPanel.Build().Count, Navigator.Items.Count);
            Assert.StartsWith(Loc.Get("panel_settings"), LastSpoken);
            Key(KeyCode.F2);
            Assert.Null(InfoPanel.Current);
            Assert.Same(menu, Navigator.Context);

            Key(KeyCode.F1, shift: true);
            Key(KeyCode.F2);
            Assert.False(InfoPanel.Current.IsKeyList);
            Key(KeyCode.F2);
            Assert.True(InfoPanel.Current.IsKeyList);
        }

        /// <summary>F5 says the screen and the focused item again.</summary>
        [Fact]
        public void F5SaysWhereYouAre()
        {
            Show("One", "Two");
            Key(KeyCode.DownArrow);
            TakeSpeech();
            Key(KeyCode.F5);
            Assert.Equal(TextUtil.Join("Test menu", "Two, " + Loc.Get("position", 2, 2)), LastSpoken);
        }

        /// <summary>F5 before the mod knows any screen still answers.</summary>
        [Fact]
        public void F5BeforeAnyScreenSaysNothingIsHere()
        {
            Key(KeyCode.F5);
            Assert.Equal(Loc.Get("nothing_here"), LastSpoken);
        }

        /// <summary>F12 looks for the screen reader again and then says which voice speaks.</summary>
        [Fact]
        public void F12LooksForTheScreenReaderAgainAndNamesTheVoice()
        {
            Speaker.UseBackendsForTests(new ScreenReader(), null);
            Speaker.DrainForTests();
            Speaker.Tick(Now);
            TakeSpeech();

            Key(KeyCode.F12);
            // Said once the speech thread has looked.
            Speaker.Tick(Now);
            Assert.Empty(Spoken);
            Speaker.DrainForTests();
            Speaker.Tick(Now);
            Assert.Equal(Loc.Get("speech_using", Loc.Get("speech_backend_nvda")), LastSpoken);
        }

        /// <summary>Escape where there is no way back says so; Backspace there stays quiet.</summary>
        [Fact]
        public void EscapeWithNoWayBackSaysSoAndBackspaceSaysNothing()
        {
            Show("One", "Two");
            Key(KeyCode.Escape);
            Assert.Equal(Loc.Get("no_back"), LastSpoken);
            TakeSpeech();
            Key(KeyCode.Backspace);
            Assert.Empty(Spoken);
        }

        /// <summary>A press that fails is said and its reason logged, not lost in silence; the keys go on working.</summary>
        [Fact]
        public void APressThatFailsSaysSoInsteadOfStayingSilent()
        {
            Show("Broken", "Two");
            Key(KeyCode.Return);
            Assert.Equal(Loc.Get("key_failed"), LastSpoken);
            Assert.Contains(Cue.Unavailable, Cues);
            Assert.Equal(KeyCode.None, AccessController.CurrentKey);
            TakeSpeech();
            Key(KeyCode.DownArrow);
            Assert.Equal("Two", Focused);
        }

        /// <summary>
        /// The game's own code for a button fails: Unity only writes it to its log, where the click looks for it (the
        /// first error counts, warnings do not), and the press says that it did not work.
        /// </summary>
        [Fact]
        public void AGameButtonWhoseOwnCodeFailsSaysSo()
        {
            var errors = new ClickErrors();
            errors.OnLog("A texture is missing.", string.Empty, LogType.Warning);
            errors.OnLog("Something is odd.", string.Empty, LogType.Error);
            errors.ThrowIfAny("Button_Load");
            errors.OnLog("InvalidOperationException: Steamworks is not initialized.", "CLoadScreen.SetState ()", LogType.Exception);
            errors.OnLog("NullReferenceException: later", string.Empty, LogType.Exception);
            var e = Assert.Throws<InvalidOperationException>(() => errors.ThrowIfAny("Button_Load"));
            Assert.Equal("the game's own code for Button_Load failed: InvalidOperationException: Steamworks is not initialized.\nCLoadScreen.SetState ()", e.Message);

            GameObject button = Unity.Object("Button_Load");
            Unity.OnClick(button, () => errors.ThrowIfAny("Button_Load"));
            Navigator.SetContext(new ButtonMenu(button));
            TakeSpeech();
            Key(KeyCode.Return);
            Assert.Same(button, Assert.Single(Unity.Clicked));
            Assert.Equal(Loc.Get("key_failed"), LastSpoken);
            Assert.Contains(Cue.Unavailable, Cues);
        }

        /// <summary>A button whose code writes its result and then fails: the result is heard first, not cut off.</summary>
        [Fact]
        public void AFailureComesAfterTheResultOfThePress()
        {
            var voice = new ScreenReader();
            Speaker.UseBackendsForTests(voice, null);
            GameObject button = Unity.Object("Button_Shoot");
            Unity.OnClick(button, () =>
            {
                Speaker.Queue("The zombie is destroyed.");
                throw new InvalidOperationException("too late");
            });
            Navigator.SetContext(new ButtonMenu(button), announce: false);
            Key(KeyCode.Return);
            Speaker.DrainForTests();
            Assert.Equal(new[] { "The zombie is destroyed.", Loc.Get("key_failed") }, voice.Heard);
        }

        /// <summary>
        /// A press that fails before it said anything is heard at once: it cuts off the older speech, and pressing again
        /// does not make the lines pile up.
        /// </summary>
        [Fact]
        public void AFailureWithNothingSaidCutsOffTheOlderSpeech()
        {
            var voice = new ScreenReader();
            Speaker.UseBackendsForTests(voice, null);
            Speaker.DrainForTests();
            GameObject button = Unity.Object("Button_Back");
            Unity.OnClick(button, () => throw new InvalidOperationException("the button is gone"));
            Navigator.SetContext(new BackMenu(button), announce: false);
            Speaker.Queue("A long tutorial text.");
            for (int i = 0; i < 5; i++)
            {
                Key(KeyCode.Escape);
                Wait(0.5f);
            }
            Speaker.DrainForTests();
            Assert.Equal(new[] { Loc.Get("key_failed") }, voice.Heard);
        }

        /// <summary>A screen whose way back presses a button of the game.</summary>
        private sealed class BackMenu : ScreenContext
        {
            private readonly GameObject button;

            public BackMenu(GameObject button)
            {
                this.button = button;
            }

            public override string Id => "test:back";

            public override string Title()
            {
                return "Test menu";
            }

            public override List<NavItem> Build()
            {
                return new List<NavItem>();
            }

            public override bool Back()
            {
                return ClickPatches.Click(button);
            }
        }

        /// <summary>A menu with one button of the game.</summary>
        private sealed class ButtonMenu : ScreenContext
        {
            private readonly GameObject button;

            public ButtonMenu(GameObject button)
            {
                this.button = button;
            }

            public override string Id => "test:button";

            public override string Title()
            {
                return "Test menu";
            }

            public override List<NavItem> Build()
            {
                return new List<NavItem> { NavItem.Button("load", () => "Load", () => ClickPatches.Click(button)) };
            }
        }

        /// <summary>Escape and Backspace both go back where the screen has a way back.</summary>
        [Fact]
        public void EscapeAndBackspaceGoBack()
        {
            TestMenu menu = Show("One", "Two");
            menu.HasBack = true;
            Key(KeyCode.Escape);
            Key(KeyCode.Backspace);
            Assert.Equal(2, menu.Backs);
            Assert.Empty(Spoken);
        }

        /// <summary>A letter jumps to the next item starting with it, and comes round to the first again.</summary>
        [Fact]
        public void ALetterJumpsToTheNextItemStartingWithIt()
        {
            Show("New game", "Load game", "Nightmare", "Quit");
            Key(KeyCode.N);
            Assert.Equal("Nightmare", Focused);
            Assert.Equal("Nightmare, " + Loc.Get("position", 3, 4), LastSpoken);
            Key(KeyCode.N);
            Assert.Equal("New game", Focused);
        }

        /// <summary>A letter no item starts with says so, and the focus stays.</summary>
        [Fact]
        public void ALetterNoItemStartsWithSaysSo()
        {
            Show("New game", "Load game");
            Key(KeyCode.Z);
            Assert.Equal(Loc.Get("no_item_letter", "Z"), LastSpoken);
            Assert.Equal("New game", Focused);
        }

        /// <summary>Control with a letter does nothing (Control alone stops speech).</summary>
        [Fact]
        public void ControlWithALetterDoesNothing()
        {
            Show("New game", "Load game");
            Key(KeyCode.L, ctrl: true);
            Assert.Empty(Spoken);
            Assert.Equal("New game", Focused);
        }

        /// <summary>The screen gets every key first; a key it uses does nothing else, and it knows the key and Shift.</summary>
        [Fact]
        public void TheScreenGetsEveryKeyFirst()
        {
            TestMenu menu = Show("One", "Two", "Three");
            menu.OwnKey = KeyCode.DownArrow;
            Key(KeyCode.DownArrow);
            Assert.Equal(new[] { KeyCode.DownArrow }, menu.Taken);
            Assert.Equal("One", Focused);
            Assert.Empty(Spoken);
            Key(KeyCode.End);
            Assert.Equal("Three", Focused);

            menu.OwnKey = KeyCode.Tab;
            Key(KeyCode.Tab, shift: true);
            Assert.True(menu.ShiftSeen);
            Assert.Equal(KeyCode.None, AccessController.CurrentKey);
            Assert.False(AccessController.CurrentShift);
        }

        /// <summary>Control+Shift+D writes the screen to the log, also before any screen is known; D alone does not.</summary>
        [Fact]
        public void ControlShiftDWritesTheScreenToTheLog()
        {
            int dumps = 0;
            AccessController.DumpForTests = () => dumps++;
            Key(KeyCode.D, shift: true, ctrl: true);
            Assert.Equal(1, dumps);

            Show("Difficulty", "Easy");
            Key(KeyCode.D);
            Key(KeyCode.D, ctrl: true);
            Assert.Equal(1, dumps);
            Assert.Equal("Difficulty", Focused);
            Key(KeyCode.D, shift: true, ctrl: true);
            Assert.Equal(2, dumps);
        }

        /// <summary>Tab and Shift+Tab move like Down and Up; Home and End go to the first and last item.</summary>
        [Fact]
        public void TabShiftTabHomeAndEndMove()
        {
            Show("One", "Two", "Three");
            Key(KeyCode.Tab);
            Assert.Equal("Two", Focused);
            Key(KeyCode.Tab, shift: true);
            Assert.Equal("One", Focused);
            Key(KeyCode.End);
            Assert.Equal("Three", Focused);
            Key(KeyCode.Home);
            Assert.Equal("One", Focused);
            Key(KeyCode.UpArrow);
            Assert.StartsWith(Loc.Get("edge_top"), LastSpoken);
        }

        /// <summary>Enter, the number pad's Enter and Space all press the focused button.</summary>
        [Fact]
        public void EnterNumberPadEnterAndSpacePressTheButton()
        {
            TestMenu menu = Show("One", "Two");
            Key(KeyCode.Return);
            Key(KeyCode.KeypadEnter);
            Key(KeyCode.Space);
            Assert.Equal(new[] { "One", "One", "One" }, menu.Pressed);
        }

        /// <summary>Left and Right change the focused item; I says its details, or the item itself when it has none.</summary>
        [Fact]
        public void LeftRightChangeAndISaysTheDetails()
        {
            TestMenu menu = Show("Volume", "Options");
            Key(KeyCode.RightArrow);
            Key(KeyCode.LeftArrow);
            Assert.Equal(new[] { 1, -1 }, menu.Changes);
            Key(KeyCode.I);
            Assert.Equal("Volume", LastSpoken);
            Key(KeyCode.DownArrow);
            Key(KeyCode.I);
            Assert.Equal("Sound and music", LastSpoken);
        }

        /// <summary>
        /// Holding Down moves on after a moment and then steadily; at the last item it stops without saying "Bottom" again.
        /// Letting go stops it.
        /// </summary>
        [Fact]
        public void HoldingAnArrowKeepsMovingAndStopsQuietlyAtTheEnd()
        {
            Show("One", "Two", "Three", "Four");
            AccessController.Press(KeyCode.DownArrow, false, false);
            Assert.Equal("Two", Focused);
            Wait(0.3f);
            AccessController.Hold(true, false, false);
            Assert.Equal("Two", Focused);
            Wait(0.2f);
            AccessController.Hold(true, false, false);
            Assert.Equal("Three", Focused);
            Wait(0.05f);
            AccessController.Hold(true, false, false);
            Assert.Equal("Three", Focused);
            Wait(0.1f);
            AccessController.Hold(true, false, false);
            Assert.Equal("Four", Focused);
            TakeSpeech();
            Wait(0.2f);
            AccessController.Hold(true, false, false);
            Wait(0.2f);
            AccessController.Hold(true, false, false);
            Assert.Equal("Four", Focused);
            Assert.Empty(Spoken);

            AccessController.Press(KeyCode.UpArrow, false, false);
            Assert.Equal("Three", Focused);
            AccessController.Hold(false, false, false);
            Wait(1f);
            AccessController.Hold(true, false, false);
            Assert.Equal("Three", Focused);
        }

        /// <summary>Only the arrows repeat: holding Enter presses once.</summary>
        [Fact]
        public void HoldingEnterPressesOnce()
        {
            TestMenu menu = Show("One", "Two");
            AccessController.Press(KeyCode.Return, false, false);
            Wait(1f);
            AccessController.Hold(true, false, false);
            Assert.Equal(new[] { "One" }, menu.Pressed);
            Assert.Equal("One", Focused);
        }
    }
}
