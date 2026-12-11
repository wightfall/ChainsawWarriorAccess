using System.Collections.Generic;
using System.Linq;
using CWAccess.Audio;
using CWAccess.Game;
using CWAccess.Nav;
using UnityEngine;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// While the game fades from one screen to the next, the old screen still answers clicks for a moment. The keys
    /// that press something wait until the new screen is there, so a quick second Enter cannot land on the screen
    /// that is going away; the player hears "One moment, the screen is changing." Everything else works as usual.
    /// </summary>
    public class KeyFadeTests : ModTest
    {
        /// <summary>Buttons that note their presses, a way back, and a key of their own (to see whether they got it).</summary>
        private sealed class FadingMenu : ScreenContext
        {
            public readonly List<string> Pressed = new List<string>();
            public int Backs;
            public readonly List<KeyCode> Taken = new List<KeyCode>();

            public override string Id => "test:fading";

            public override string Title()
            {
                return "Fading menu";
            }

            public override List<NavItem> Build()
            {
                var items = new List<NavItem>();
                foreach (string n in new[] { "New game", "Load game", "Options" })
                {
                    string name = n;
                    items.Add(NavItem.Button(name, () => name, () => Pressed.Add(name)));
                }
                return items;
            }

            public override bool HandleKey(KeyCode key, bool shift, bool ctrl)
            {
                Taken.Add(key);
                return false;
            }

            public override bool Back()
            {
                Backs++;
                return true;
            }
        }

        private FadingMenu Show()
        {
            var menu = new FadingMenu();
            Navigator.SetContext(menu);
            TakeSpeech();
            return menu;
        }

        /// <summary>The game's fade panel is shown: G.Transitioning.</summary>
        private GameObject StartFade()
        {
            GameObject alpha = Unity.Object("AlphaPanel");
            CUIManager.mpAlpha = alpha;
            return alpha;
        }

        private static void Key(KeyCode key, bool shift = false)
        {
            AccessController.InjectKey(key, shift, false);
        }

        /// <summary>Enter during a fade presses nothing and says to wait a moment.</summary>
        [Fact]
        public void EnterDuringAFadePressesNothing()
        {
            FadingMenu menu = Show();
            StartFade();
            Key(KeyCode.Return);
            Assert.Empty(menu.Pressed);
            Assert.Equal(Loc.Get("wait_fade"), LastSpoken);
        }

        /// <summary>Every key that presses something waits, before the screen sees it: Enter, Space, 1 to 4, F, Escape, Backspace, Shift+E.</summary>
        [Fact]
        public void EveryKeyThatPressesSomethingWaits()
        {
            FadingMenu menu = Show();
            StartFade();
            var keys = new List<KeyCode>
            {
                KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Space, KeyCode.Escape, KeyCode.Backspace,
                KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4,
                KeyCode.Keypad1, KeyCode.Keypad2, KeyCode.Keypad3, KeyCode.Keypad4, KeyCode.F,
            };
            foreach (KeyCode key in keys)
            {
                TakeSpeech();
                Key(key);
                Assert.Equal(Loc.Get("wait_fade"), LastSpoken);
            }
            TakeSpeech();
            Key(KeyCode.E, shift: true);
            Assert.Equal(Loc.Get("wait_fade"), LastSpoken);
            Assert.Empty(menu.Pressed);
            Assert.Equal(0, menu.Backs);
            Assert.Empty(menu.Taken);
        }

        /// <summary>The board's 1 to 4 wait as well, and click the choice once the fade is over.</summary>
        [Fact]
        public void TheBoardsChoicesWaitForTheFade()
        {
            FakeGame.Start();
            FakeGame.Texts("PlayerAction_Escape", "Escape");
            CUIScreen hud = FakeGame.Hud(Unity, EActionType.AT_Escape);
            Navigator.SetContext(new Board(null));
            GameObject alpha = StartFade();
            Key(KeyCode.Alpha1);
            Key(KeyCode.Keypad1);
            Assert.Empty(Unity.Clicked);
            Assert.Equal(Loc.Get("wait_fade"), LastSpoken);

            Unity.Hide(alpha);
            Key(KeyCode.Keypad1);
            Assert.Same(FakeGame.Buttons(hud)[0], Unity.Clicked.Single());
        }

        /// <summary>Moving, reading and the help keep working during a fade: they press nothing.</summary>
        [Fact]
        public void MovingAndReadingWorkDuringAFade()
        {
            FadingMenu menu = Show();
            StartFade();
            Key(KeyCode.DownArrow);
            Assert.Equal("Load game", Navigator.Focused.Key);
            Key(KeyCode.O);
            Assert.Equal("Options", Navigator.Focused.Key);
            Key(KeyCode.Home);
            Key(KeyCode.I);
            Assert.Equal("New game", LastSpoken);
            Key(KeyCode.F1);
            Assert.EndsWith(Loc.Get("keys_more"), LastSpoken);
            Key(KeyCode.F5);
            Assert.StartsWith("Fading menu", LastSpoken);
            Assert.DoesNotContain(Loc.Get("wait_fade"), Spoken);
            Assert.Empty(menu.Pressed);
        }

        /// <summary>The mod's own lists are not the game's: during a fade Enter plays a sound cue there and Escape closes them.</summary>
        [Fact]
        public void TheModsOwnListsWorkDuringAFade()
        {
            Show();
            StartFade();
            Key(KeyCode.F1, shift: true);
            Assert.NotNull(InfoPanel.Current);
            Assert.True(Navigator.FocusKey("cue" + Cue.Dice, speak: false));
            TakeSpeech();
            Key(KeyCode.Return);
            Assert.Contains(Cue.Dice, Cues);
            Key(KeyCode.Escape);
            Assert.Null(InfoPanel.Current);
            Assert.DoesNotContain(Loc.Get("wait_fade"), Spoken);
        }

        /// <summary>Once the fade is over the keys act again, and a new fade holds them back again.</summary>
        [Fact]
        public void KeysActAgainWhenTheFadeIsOver()
        {
            FadingMenu menu = Show();
            GameObject alpha = StartFade();
            Key(KeyCode.Return);
            Unity.Hide(alpha);
            Key(KeyCode.Return);
            Assert.Equal(new[] { "New game" }, menu.Pressed);

            Unity.Show(alpha);
            Key(KeyCode.Return);
            Assert.Equal(Loc.Get("wait_fade"), LastSpoken);
            Assert.Single(menu.Pressed);
        }

        /// <summary>
        /// A fade panel that never goes away does not lock the player out: after LongestFade seconds, counted from the
        /// start of the fade (the game's frames ask every frame), the keys act again.
        /// </summary>
        [Fact]
        public void AFadeThatNeverEndsStopsHoldingKeysBack()
        {
            FadingMenu menu = Show();
            StartFade();
            Assert.True(AccessController.Fading());
            Wait(AccessController.LongestFade - 0.5f);
            Key(KeyCode.Return);
            Assert.Empty(menu.Pressed);
            Wait(1f);
            Assert.False(AccessController.Fading());
            Key(KeyCode.Return);
            Assert.Equal(new[] { "New game" }, menu.Pressed);
        }
    }
}
