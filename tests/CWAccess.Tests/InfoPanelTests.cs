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
    /// The mod's own lists (equipment E, game log L, all keys Shift+F1, settings F2): they open over the screen, close
    /// with Escape, Backspace or the key that opened them, go back to the list they were opened from, and leave the
    /// focus of the screen or list underneath where it was.
    /// </summary>
    public class InfoPanelTests : ModTest
    {
        /// <summary>A menu of plain buttons.</summary>
        private sealed class Menu : ScreenContext
        {
            private readonly string title;
            private readonly NavItem[] buttons;

            public Menu(string title, params NavItem[] buttons)
            {
                this.title = title;
                this.buttons = buttons;
            }

            public override string Id => "test:" + title;

            public override string Title()
            {
                return title;
            }

            public override List<NavItem> Build()
            {
                return buttons.ToList();
            }
        }

        private static NavItem Button(string name)
        {
            return NavItem.Button(name, () => name, () => { });
        }

        private static List<NavItem> Lines(params string[] texts)
        {
            return texts.Select((t, i) => NavItem.Label("line" + i, () => t)).ToList();
        }

        /// <summary>A menu with these buttons, the first focused, nothing said yet.</summary>
        private Menu ShowMenu(params string[] names)
        {
            var menu = new Menu("Difficulty", names.Select(Button).ToArray());
            Navigator.SetContext(menu, announce: false);
            TakeSpeech();
            return menu;
        }

        /// <summary>The game board of a game in progress, nothing said yet.</summary>
        private Board ShowBoard()
        {
            FakeGame.Start();
            var board = new Board(null);
            Navigator.SetContext(board, announce: false);
            TakeSpeech();
            return board;
        }

        private static void Press(KeyCode key, bool shift = false, bool ctrl = false)
        {
            AccessController.InjectKey(key, shift, ctrl);
        }

        [Fact]
        public void AListOpensWithItsCueItsTitleAndItsFirstItem()
        {
            ShowMenu("One", "Two");
            InfoPanel.Open("Things", Lines("a", "b", "c"));
            Assert.Equal(new[] { Cue.PanelOpen }, Cues);
            Assert.Equal("Things, 3 items. a, 1 of 3", LastSpoken);
            Assert.Same(InfoPanel.Current, Navigator.Context);
            InfoPanel.Close();
            InfoPanel.Open("Thing", Lines("a", "z"), startAtEnd: true);
            Assert.Equal("Thing, 2 items. z, 2 of 2", LastSpoken);
            InfoPanel.Close();
            InfoPanel.Open("Thing", Lines("a"));
            Assert.Equal("Thing, 1 item. a, 1 of 1", LastSpoken);
        }

        [Fact]
        public void EscapeClosesTheListAndTheScreenKeepsItsFocus()
        {
            Menu menu = ShowMenu("Easy", "Medium", "Hard", "Cancel");
            Navigator.FocusKey("Cancel", speak: false);
            Press(KeyCode.F2);
            Assert.NotNull(InfoPanel.Current);
            TakeSpeech();
            Press(KeyCode.Escape);
            // "Closed." first; the item waits for it instead of cutting it off.
            Assert.Equal(new[] { Loc.Get("panel_closed"), "Cancel, 4 of 4" }, Spoken);
            Assert.Equal(new[] { Cue.PanelClose }, Cues);
            Assert.Same(menu, Navigator.Context);
            Assert.Null(InfoPanel.Current);

            Press(KeyCode.F1, shift: true);
            Press(KeyCode.Backspace);
            Assert.Null(InfoPanel.Current);
            Assert.Equal("Cancel", Navigator.Focused.Key);
        }

        [Fact]
        public void EAndLOnTheBoardCloseTheirOwnLists()
        {
            Board board = ShowBoard();
            Press(KeyCode.E);
            Assert.StartsWith(Loc.Get("panel_equipment"), LastSpoken);
            Press(KeyCode.E);
            Assert.Null(InfoPanel.Current);
            Assert.Same(board, Navigator.Context);
            Assert.Contains(Loc.Get("panel_closed"), Spoken);

            GameLog.Add("You enter the house.");
            Press(KeyCode.L);
            Assert.StartsWith(Loc.Get("panel_log"), LastSpoken);
            Press(KeyCode.L);
            Assert.Null(InfoPanel.Current);
            Assert.Same(board, Navigator.Context);
        }

        /// <summary>Choices that come while a list covers the board are said once the list is closed, and only once.</summary>
        [Fact]
        public void ChoicesThatComeUnderAListAreSaidWhenItCloses()
        {
            CGame game = FakeGame.Start();
            game.meGameState = EGameState.GS_PreAction;
            FakeGame.Texts("PlayerAction_Wait", "Wait", "PlayerAction_Escape", "Escape");
            CUIScreen hud = FakeGame.Hud(Unity, EActionType.AT_Wait);
            Navigator.SetContext(new Board(null), announce: false);
            GameWatcher.Tick();
            Press(KeyCode.L);
            FakeGame.Actions(hud, EActionType.AT_Escape);
            TakeSpeech();
            Wait(0.2f);
            GameWatcher.Tick();
            Assert.Empty(Spoken);
            // The list is closed over the board: ScreenTracker finds no screen here, so it goes back to the board under it.
            Press(KeyCode.Escape);
            Assert.IsType<Board>(Navigator.Context);
            TakeSpeech();
            Wait(0.2f);
            GameWatcher.Tick();
            Assert.Equal(new[] { Board.ActionsSummary() }, Spoken);
            Assert.Equal(new[] { Cue.Choices }, Cues);
            TakeSpeech();
            Wait(0.2f);
            GameWatcher.Tick();
            Assert.Empty(Spoken);
        }

        /// <summary>
        /// A new card that is dealt while a list covers the board: once the list is closed the player hears how to turn it
        /// over, from the hint, or from the item in focus when that is the card.
        /// </summary>
        [Theory]
        [InlineData("status", true)]
        [InlineData("turn", false)]
        public void ACardDealtUnderAListIsHintedWhenItCloses(string focus, bool hint)
        {
            CGame game = FakeGame.Start();
            FakeGame.Hud(Unity);
            game.mpHouseCard = Unity.Add<HouseCard>(Unity.Object("Card"));
            game.meGameState = EGameState.GS_PreAction;
            var board = new Board(null);
            Navigator.SetContext(board, announce: false);
            Assert.True(Navigator.FocusKey(focus, speak: false));
            game.meGameState = EGameState.GS_Responce;
            Navigator.Tick();
            Wait(2f);
            Press(KeyCode.L);
            game.meGameState = EGameState.GS_PreAction;
            Wait(2f);
            Navigator.Tick();
            TakeSpeech();
            Press(KeyCode.Escape);
            Assert.Same(board, Navigator.Context);
            Wait(0.1f);
            Navigator.Tick();
            Assert.Equal(hint, Spoken.Contains(Loc.Get("hint_turn_card")));
            Assert.Equal(!hint, Spoken.Any(s => s.StartsWith("Turn over the card")));
            Assert.Equal("turn", Navigator.Focused.Key);
        }

        [Fact]
        public void ShiftF1AndF2CloseTheirOwnLists()
        {
            ShowMenu("One", "Two");
            Press(KeyCode.F1, shift: true);
            Assert.True(InfoPanel.Current.IsKeyList);
            Press(KeyCode.F1, shift: true);
            Assert.Null(InfoPanel.Current);
            Press(KeyCode.F2);
            Assert.StartsWith(Loc.Get("panel_settings"), LastSpoken);
            Press(KeyCode.F2);
            Assert.Null(InfoPanel.Current);
            Assert.Equal("One", Navigator.Focused.Key);
            Assert.Equal(Loc.Get("panel_closed"), Spoken[Spoken.Count - 2]);
        }

        [Fact]
        public void OtherKeysDoNotCloseTheList()
        {
            ShowBoard();
            Press(KeyCode.E);
            InfoPanel list = InfoPanel.Current;
            Press(KeyCode.E, shift: true);
            Press(KeyCode.E, ctrl: true);
            Press(KeyCode.F1);
            Assert.Same(list, InfoPanel.Current);
            // F1 says the list's keys, closing key included.
            Assert.Contains(KeyHelp.Lines("help_panel_equipment").Last(), LastSpoken);
        }

        [Fact]
        public void KeysThatWorkInsideAListNeverCloseIt()
        {
            var menu = new Menu("Menu", NavItem.Button("open", () => "Open", () => InfoPanel.Open("Things", Lines("a", "b"))));
            Navigator.SetContext(menu, announce: false);
            // Enter opened the list: Enter in the list presses its items.
            Press(KeyCode.Return);
            InfoPanel list = InfoPanel.Current;
            Assert.NotNull(list);
            Press(KeyCode.Return);
            Assert.Equal("a", LastSpoken);
            Assert.Same(list, InfoPanel.Current);
        }

        [Fact]
        public void AListOpenedOverAListGoesBackToItWithItsFocus()
        {
            Board board = ShowBoard();
            foreach (string m in new[] { "one", "two", "three", "four", "five" }) GameLog.Add("Message " + m);
            // The log starts at the newest message.
            Press(KeyCode.L);
            Press(KeyCode.UpArrow);
            InfoPanel log = InfoPanel.Current;
            Press(KeyCode.F1, shift: true);
            Assert.NotSame(log, InfoPanel.Current);
            TakeSpeech();
            Press(KeyCode.Escape);
            Assert.Same(log, InfoPanel.Current);
            Assert.Same(log, Navigator.Context);
            Assert.Equal(new[] { Loc.Get("panel_closed"), "Message four, 4 of 5" }, Spoken);
            Press(KeyCode.Escape);
            Assert.Null(InfoPanel.Current);
            Assert.Same(board, Navigator.Context);
        }

        [Fact]
        public void ShiftF1OverTheEquipmentGoesBackToTheEquipment()
        {
            Board board = ShowBoard();
            Press(KeyCode.E);
            InfoPanel equipment = InfoPanel.Current;
            Press(KeyCode.F1, shift: true);
            Press(KeyCode.Escape);
            Assert.Same(equipment, InfoPanel.Current);
            // Back in the equipment, E closes it.
            Press(KeyCode.E);
            Assert.Null(InfoPanel.Current);
            Assert.Same(board, Navigator.Context);
        }

        [Fact]
        public void F2UnderTheKeyListGoesBackToTheSettings()
        {
            ShowMenu("One", "Two");
            Press(KeyCode.F2);
            InfoPanel settings = InfoPanel.Current;
            Press(KeyCode.DownArrow);
            Press(KeyCode.DownArrow);
            string focused = Navigator.Focused.Key;
            Press(KeyCode.F1, shift: true);
            TakeSpeech();
            Press(KeyCode.F2);
            Assert.Same(settings, InfoPanel.Current);
            Assert.Equal(focused, Navigator.Focused.Key);
            Assert.Equal(Loc.Get("panel_closed"), Spoken[0]);
            Assert.Equal(new[] { Cue.PanelClose }, Cues);
            Press(KeyCode.F2);
            Assert.Null(InfoPanel.Current);
            Assert.Equal("One", Navigator.Focused.Key);
        }

        [Fact]
        public void WhenTheGameMovedToAnotherScreenThatScreenIsAnnouncedAfterTheList()
        {
            ShowMenu("One", "Two");
            InfoPanel.Open("Things", Lines("a"));
            FakeGame.Start();
            FakeGame.Screen(Unity, "Game");
            TakeSpeech();
            Press(KeyCode.Escape);
            Assert.IsType<Board>(Navigator.Context);
            Assert.Equal(Loc.Get("panel_closed"), Spoken[0]);
            Assert.StartsWith(Loc.Get("screen_board"), Spoken[1]);
            Assert.Equal(new[] { Cue.PanelClose, Cue.Screen }, Cues);
        }

        [Fact]
        public void WithNoScreenUnderneathTheListStillCloses()
        {
            InfoPanel.Open("Things", Lines("a"));
            TakeSpeech();
            Press(KeyCode.Escape);
            Assert.Null(InfoPanel.Current);
            Assert.Null(Navigator.Context);
            Assert.Equal(new[] { Loc.Get("panel_closed") }, Spoken);
        }
    }
}
