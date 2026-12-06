using System;
using System.Collections.Generic;
using System.Linq;
using CWAccess.Audio;
using CWAccess.Nav;
using CWAccess.Speech;
using UnityEngine;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The keyboard focus on every screen: moving with the arrows, Tab, Home, End, Page Up / Page Down and letters,
    /// pressing, switching, changing and reading the focused item, with what is said and the sound cues.
    /// </summary>
    public class NavigatorTests : ModTest
    {
        /// <summary>A screen whose items the test sets (and may change between refreshes).</summary>
        private sealed class Page : ScreenContext
        {
            private readonly string title;
            private readonly string intro;
            public List<NavItem> List;
            public bool SayFocus = true;

            public Page(string title, string intro, params NavItem[] items)
            {
                this.title = title;
                this.intro = intro;
                List = items.ToList();
            }

            public override string Id => "test:" + title;

            public override string Title()
            {
                return title;
            }

            public override string Intro()
            {
                return intro;
            }

            public override bool AnnounceFocusOnEnter => SayFocus;

            public override List<NavItem> Build()
            {
                return new List<NavItem>(List);
            }
        }

        private static NavItem Button(string name, Action press = null)
        {
            return NavItem.Button(name, () => name, press ?? (() => { }));
        }

        private static NavItem[] Buttons(params string[] names)
        {
            return names.Select(n => Button(n)).ToArray();
        }

        /// <summary>A screen of these items, focused on the first one, with nothing said yet.</summary>
        private Page Show(params NavItem[] items)
        {
            var page = new Page("Menu", null, items);
            Navigator.SetContext(page, announce: false);
            TakeSpeech();
            return page;
        }

        private static void Press(KeyCode key, bool shift = false, bool ctrl = false)
        {
            AccessController.InjectKey(key, shift, ctrl);
        }

        [Fact]
        public void ArrowsAndTabMoveWithTheMoveCueAndSayTopOrBottomAtTheEnds()
        {
            Show(Buttons("One", "Two", "Three"));
            Press(KeyCode.DownArrow);
            Assert.Equal("Two, 2 of 3", LastSpoken);
            Assert.Equal(new[] { Cue.Move }, Cues);
            TakeSpeech();
            Press(KeyCode.Tab);
            Assert.Equal("Three, 3 of 3", LastSpoken);
            Assert.Equal(new[] { Cue.Move }, Cues);
            TakeSpeech();
            Press(KeyCode.Tab);
            Assert.Equal(Loc.Get("edge_bottom") + " Three, 3 of 3", LastSpoken);
            Assert.Equal(new[] { Cue.Edge }, Cues);
            TakeSpeech();
            Press(KeyCode.Tab, shift: true);
            Assert.Equal("Two, 2 of 3", LastSpoken);
            Press(KeyCode.UpArrow);
            Assert.Equal("One, 1 of 3", LastSpoken);
            Assert.Equal(new[] { Cue.Move, Cue.Move }, Cues);
            TakeSpeech();
            Press(KeyCode.UpArrow);
            Assert.Equal(Loc.Get("edge_top") + " One, 1 of 3", LastSpoken);
            Assert.Equal(new[] { Cue.Edge }, Cues);
        }

        [Fact]
        public void HomeAndEndGoToTheFirstAndTheLastItem()
        {
            Show(Buttons("One", "Two", "Three", "Four"));
            Press(KeyCode.End);
            Assert.Equal("Four, 4 of 4", LastSpoken);
            Assert.Equal(new[] { Cue.Move }, Cues);
            TakeSpeech();
            // Already there: the item is said again, without a move.
            Press(KeyCode.End);
            Assert.Equal("Four, 4 of 4", LastSpoken);
            Assert.Empty(Cues);
            Press(KeyCode.Home);
            Assert.Equal("One, 1 of 4", LastSpoken);
            Assert.Equal(new[] { Cue.Move }, Cues);
        }

        [Fact]
        public void PageUpAndPageDownGoFromGroupToGroup()
        {
            NavItem[] items = Buttons("a1", "a2", "b1", "b2", "c1");
            foreach (NavItem i in items) i.Group = i.Key.Substring(0, 1);
            Show(items);
            Press(KeyCode.PageDown);
            Assert.Equal("b1, 3 of 5", LastSpoken);
            Press(KeyCode.PageDown);
            Assert.Equal("c1, 5 of 5", LastSpoken);
            Assert.Equal(new[] { Cue.Move, Cue.Move }, Cues);
            TakeSpeech();
            Press(KeyCode.PageDown);
            Assert.Equal(Loc.Get("edge_bottom") + " c1, 5 of 5", LastSpoken);
            Assert.Equal(new[] { Cue.Edge }, Cues);
            Press(KeyCode.PageUp);
            Assert.Equal("b1, 3 of 5", LastSpoken);
            Press(KeyCode.DownArrow);
            // Inside a group Page Up goes to the start of the group first.
            Press(KeyCode.PageUp);
            Assert.Equal("b1, 3 of 5", LastSpoken);
            Press(KeyCode.PageUp);
            Assert.Equal("a1, 1 of 5", LastSpoken);
            TakeSpeech();
            Press(KeyCode.PageUp);
            Assert.Equal(Loc.Get("edge_top") + " a1, 1 of 5", LastSpoken);
            Assert.Equal(new[] { Cue.Edge }, Cues);
        }

        [Fact]
        public void PageUpAndPageDownMoveTenItemsInALongListWithoutGroups()
        {
            Show(Enumerable.Range(1, 25).Select(n => NavItem.Label("m" + n, () => "Message " + n)).ToArray());
            Press(KeyCode.PageDown);
            Assert.Equal("Message 11, 11 of 25", LastSpoken);
            Press(KeyCode.PageDown);
            Press(KeyCode.PageDown);
            Assert.Equal("Message 25, 25 of 25", LastSpoken);
            TakeSpeech();
            Press(KeyCode.PageDown);
            Assert.Equal(Loc.Get("edge_bottom") + " Message 25, 25 of 25", LastSpoken);
            Assert.Equal(new[] { Cue.Edge }, Cues);
            Press(KeyCode.PageUp);
            Assert.Equal("Message 15, 15 of 25", LastSpoken);
        }

        [Fact]
        public void ALetterJumpsToTheNextItemStartingWithItAndWrapsAround()
        {
            Show(Buttons("Apple", "Banana", "Avocado", "Cherry"));
            Press(KeyCode.A);
            Assert.Equal("Avocado, 3 of 4", LastSpoken);
            Assert.Equal(new[] { Cue.Move }, Cues);
            // From the third item the next A is the first one again.
            Press(KeyCode.A);
            Assert.Equal("Apple, 1 of 4", LastSpoken);
            Press(KeyCode.B);
            Assert.Equal("Banana, 2 of 4", LastSpoken);
            TakeSpeech();
            // The only item with that letter is the focused one: it is said again, without a move.
            Press(KeyCode.B);
            Assert.Equal("Banana, 2 of 4", LastSpoken);
            Assert.Empty(Cues);
        }

        [Fact]
        public void ALetterNoItemStartsWithSaysSoAndTheFocusStays()
        {
            Show(Buttons("Apple", "Banana"));
            Press(KeyCode.DownArrow);
            Press(KeyCode.Z);
            Assert.Equal(Loc.Get("no_item_letter", "Z"), LastSpoken);
            Assert.Equal("Banana", Navigator.Focused.Key);
        }

        [Fact]
        public void EnterOnAPieceOfTextSaysTheText()
        {
            Show(NavItem.Label("info", () => "Three points left"));
            Press(KeyCode.Return);
            Assert.Equal("Three points left", LastSpoken);
            Assert.Empty(Cues);
        }

        [Fact]
        public void EnterOnAGreyedOutControlSaysUnavailableAndDoesNotPressIt()
        {
            bool pressed = false;
            GameObject go = Unity.Object("Button_Load");
            Unity.Grey(go);
            Show(new NavItem { Key = "load", Go = go, Text = () => "Load", Activate = () => pressed = true });
            Press(KeyCode.Return);
            Assert.Equal(Loc.Get("state_unavailable"), LastSpoken);
            Assert.Equal(new[] { Cue.Unavailable }, Cues);
            Assert.False(pressed);
            Unity.Grey(go, false);
            TakeSpeech();
            Press(KeyCode.KeypadEnter);
            Assert.True(pressed);
            Assert.Equal(new[] { Cue.Activate }, Cues);
        }

        [Fact]
        public void EnterOnACheckboxPlaysTheSwitchedOnOrOffCue()
        {
            GameObject go = Unity.Object("Toggle_Subtitles");
            UICheckbox box = Unity.Add<UICheckbox>(go);
            Show(new NavItem
            {
                Key = "subtitles",
                Go = go,
                IsSwitch = true,
                Text = () => "Subtitles, " + (box.isChecked ? "on" : "off"),
                Activate = () => FakeGame.SetField(box, "mChecked", !box.isChecked),
            });
            Press(KeyCode.Return);
            Assert.Equal(new[] { Cue.ToggleOn }, Cues);
            Cues.Clear();
            Press(KeyCode.Return);
            Assert.Equal(new[] { Cue.ToggleOff }, Cues);
        }

        /// <summary>An F2 switch plays only its own on or off cue, not a press cue before it.</summary>
        [Fact]
        public void TheModsOwnSwitchPlaysOnlyItsOnOrOffCue()
        {
            bool on = false;
            Show(new NavItem
            {
                Key = "cues",
                IsSwitch = true,
                Text = () => "Sound cues, " + (on ? "on" : "off"),
                Activate = () =>
                {
                    on = !on;
                    Audio.CuePlayer.Play(on ? Cue.ToggleOn : Cue.ToggleOff);
                },
            });
            Press(KeyCode.Return);
            Assert.Equal(new[] { Cue.ToggleOn }, Cues);
        }

        [Fact]
        public void AGameControlThatReadsDifferentlyRightAfterThePressIsSaidAgain()
        {
            string label = "Empty slot";
            GameObject go = Unity.Object("Button_Save_01");
            Show(new NavItem { Key = "slot1", Go = go, Text = () => label, Activate = () => { } });
            Press(KeyCode.Return);
            // The game renames the slot a few frames later.
            label = "Slot 1, saved";
            Wait(0.2f);
            Navigator.Tick();
            Assert.Equal("Slot 1, saved", LastSpoken);
        }

        [Fact]
        public void AChangeMoreThanAMomentAfterThePressIsNotSaid()
        {
            string label = "Empty slot";
            GameObject go = Unity.Object("Button_Save_01");
            Show(new NavItem { Key = "slot1", Go = go, Text = () => label, Activate = () => { } });
            Press(KeyCode.Return);
            Wait(0.7f);
            Navigator.Tick();
            label = "Slot 1, saved";
            Wait(0.5f);
            Navigator.Tick();
            Assert.Empty(Spoken);
        }

        [Fact]
        public void APressIsNotFollowedOntoTheNextScreen()
        {
            GameObject go = Unity.Object("Button_OK");
            Show(new NavItem { Key = "ok", Go = go, Text = () => "OK", Activate = () => { } });
            Press(KeyCode.Return);
            // The press opened another screen whose first item happens to have the same key.
            Navigator.SetContext(new Page("Next", null, new NavItem { Key = "ok", Go = Unity.Object("Button_OK"), Text = () => "Other OK", Activate = () => { } }), announce: false);
            Wait(0.5f);
            Navigator.Tick();
            Assert.Empty(Spoken);
        }

        [Fact]
        public void SpaceUsesTheItemsOwnToggleAndOtherwisePressesIt()
        {
            var done = new List<string>();
            Show(
                new NavItem { Key = "card", Text = () => "Shotgun", Activate = () => done.Add("chosen"), Toggle = () => done.Add("selected") },
                NavItem.Button("ok", () => "OK", () => done.Add("ok")));
            Press(KeyCode.Space);
            Press(KeyCode.Return);
            Press(KeyCode.DownArrow);
            Press(KeyCode.Space);
            Assert.Equal(new[] { "selected", "chosen", "ok" }, done);
        }

        [Fact]
        public void LeftAndRightChangeTheItemsThatCanBeChanged()
        {
            var steps = new List<int>();
            Show(new NavItem { Key = "volume", Text = () => "Volume", Adjust = d => steps.Add(d) }, NavItem.Label("text", () => "Text"));
            Press(KeyCode.LeftArrow);
            Press(KeyCode.RightArrow);
            Assert.Equal(new[] { -1, 1 }, steps);
            Press(KeyCode.DownArrow);
            TakeSpeech();
            Press(KeyCode.RightArrow);
            Assert.Empty(Spoken);
            Assert.Equal(new[] { -1, 1 }, steps);
        }

        [Fact]
        public void ISaysTheDetailsOrElseTheItemsText()
        {
            Show(
                new NavItem { Key = "a", Text = () => "Shotgun", Details = () => "Shotgun. Hits on 7 or more." },
                new NavItem { Key = "b", Text = () => "Knife" },
                new NavItem { Key = "c", Text = () => "Rope", Details = () => string.Empty },
                new NavItem { Key = "d", Text = () => "Grenade", Details = () => throw new InvalidOperationException("no card") });
            Press(KeyCode.I);
            Assert.Equal("Shotgun. Hits on 7 or more.", LastSpoken);
            foreach (string text in new[] { "Knife", "Rope", "Grenade" })
            {
                Press(KeyCode.DownArrow);
                Press(KeyCode.I);
                Assert.Equal(text, LastSpoken);
            }
        }

        [Fact]
        public void ARefreshKeepsTheFocusedItemByItsKeyOrElseByItsPlace()
        {
            Page page = Show(Buttons("a", "b", "c", "d"));
            Navigator.FocusKey("c", speak: false);
            page.List = Buttons("x", "c", "y").ToList();
            Navigator.Rebuild();
            Assert.Equal("c", Navigator.Focused.Key);
            // c is gone: the focus stays at its place.
            page.List = Buttons("p", "q", "r").ToList();
            Navigator.Rebuild();
            Assert.Equal("q", Navigator.Focused.Key);
            // Fewer items than the place: the last one.
            page.List = Buttons("z").ToList();
            Navigator.Rebuild();
            Assert.Equal("z", Navigator.Focused.Key);
            // A gap in the list is left out.
            page.List = new List<NavItem> { null, Button("w"), null };
            Navigator.Rebuild();
            Assert.Single(Navigator.Items);
            Assert.Equal("w", Navigator.Focused.Key);
        }

        [Fact]
        public void AnEmptyListSaysNothingHere()
        {
            Show();
            foreach (KeyCode key in new[] { KeyCode.DownArrow, KeyCode.UpArrow, KeyCode.Home, KeyCode.End, KeyCode.PageDown, KeyCode.Return, KeyCode.Space, KeyCode.I })
            {
                TakeSpeech();
                Press(key);
                Assert.Equal(Loc.Get("nothing_here"), LastSpoken);
            }
            Navigator.SayFocused();
            Assert.Equal(Loc.Get("nothing_here"), LastSpoken);
            Assert.Null(Navigator.Focused);
        }

        [Fact]
        public void OpeningAScreenSaysItsTitleIntroAndFocusedItemWithItsPlace()
        {
            var page = new Page("Options", "Change how the game plays", NavItem.Label("info", () => "Version 1.0"), Button("Music"), Button("Back"));
            Navigator.SetContext(page);
            // The first item that can be pressed has the focus.
            Assert.Equal("Options. Change how the game plays. Music, 2 of 3", LastSpoken);
            Assert.Equal(new[] { Cue.Screen }, Cues);
            TakeSpeech();
            page.SayFocus = false;
            Navigator.SetContext(page);
            Assert.Equal("Options. Change how the game plays", LastSpoken);
            TakeSpeech();
            Navigator.SetContext(page, announce: false);
            Assert.Empty(Spoken);
            Assert.Empty(Cues);
        }

        [Fact]
        public void AMarkPutsTheFocusBackOnlyOnItsOwnScreen()
        {
            Assert.Null(Navigator.MarkFocus());
            Page menu = Show(Buttons("One", "Two", "Three"));
            Navigator.FocusIndex(2, speak: false);
            FocusMark mark = Navigator.MarkFocus();
            Navigator.SetContext(new Page("Other", null, Buttons("x", "y", "z")), announce: false, back: mark);
            Assert.Equal("x", Navigator.Focused.Key);
            Navigator.SetContext(menu, announce: false, back: mark);
            Assert.Equal("Three", Navigator.Focused.Key);
            // The marked item is gone: its place.
            menu.List = Buttons("A", "B", "C", "D").ToList();
            Navigator.SetContext(menu, announce: false, back: mark);
            Assert.Equal("C", Navigator.Focused.Key);
        }
    }
}
