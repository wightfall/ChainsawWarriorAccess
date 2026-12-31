using System.Collections.Generic;
using System.Linq;
using CWAccess.Audio;
using CWAccess.Game;
using CWAccess.Nav;
using CWAccess.Patches;
using UnityEngine;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The letter keys of the game board: each says its part of the game, E and L open lists that the same key closes,
    /// Shift+E opens the equipment cards screen when it can be opened, Escape opens the pause menu, and outside a game the
    /// board's keys say so instead of jumping to an item.
    /// </summary>
    public class BoardKeyTests : ModTest
    {
        [Fact]
        public void TheStatusLettersSayTheirPartOfTheStatus()
        {
            CGame game = FakeGame.Start();
            game.mpPlayer.mnEquipmentPoints = 7;
            game.mpPlayer.mnCurrentTime = 100;
            var board = new Board(null);
            Assert.Equal(Status.Summary(), Say(board, KeyCode.S));
            Assert.Equal(TextUtil.Join(Status.Wounds(), Status.Endurance()), Say(board, KeyCode.W));
            Assert.Equal(TextUtil.Join(Status.Fighting(), Status.Skill()), Say(board, KeyCode.H));
            Assert.Equal(Status.TimeText(100), Say(board, KeyCode.T));
            Assert.Equal(Loc.Get("stat_points", 7), Say(board, KeyCode.P));
        }

        [Fact]
        public void NSaysWhereInTheDeckYouAreOrThatThereIsNoCardYet()
        {
            CGame game = FakeGame.Start();
            var board = new Board(null);
            Assert.Equal(Loc.Get("card_none"), Say(board, KeyCode.N));
            game.mlCurrentDeck = new List<StatsCardBase> { new StatsCardBase(), new StatsCardBase() };
            game.mlCurrentDiscard = new List<StatsCardBase> { new StatsCardBase() };
            Assert.Equal(Status.Deck(), Say(board, KeyCode.N));
            Assert.StartsWith(Loc.Get("deck_position", Loc.Get("deck_one"), 2, 3), LastSpoken);
        }

        [Fact]
        public void DSaysTheLastRollOrThatThereWasNone()
        {
            FakeGame.Start();
            var board = new Board(null);
            Assert.Equal(Loc.Get("no_dice_yet"), Say(board, KeyCode.D));
            Dice.LastRoll = "Rolled 4 and 3: 7";
            Assert.Equal("Rolled 4 and 3: 7", Say(board, KeyCode.D));
        }

        [Fact]
        public void RSaysThereIsNoMessageWhenTheBoxIsEmpty()
        {
            FakeGame.Start();
            Assert.Equal(Loc.Get("no_message"), Say(new Board(null), KeyCode.R));
        }

        /// <summary>The board's first item is what R says: no empty "Message:" without a message box, and then the tip on screen.</summary>
        [Fact]
        public void TheMessageItemIsNeverEmpty()
        {
            FakeGame.Start();
            NavItem message = new Board(null).Build().Single(i => i.Key == "message");
            Assert.Equal(Loc.Get("no_message"), message.Speak());
            TutorialBoxPatch.Current = "Press F to turn over the card.";
            Assert.Equal(Loc.Get("item_message", "Press F to turn over the card."), message.Speak());
        }

        [Theory]
        [InlineData(KeyCode.F)]
        [InlineData(KeyCode.S)]
        [InlineData(KeyCode.Alpha1)]
        [InlineData(KeyCode.E)]
        [InlineData(KeyCode.L)]
        public void OutsideAGameTheBoardKeysSaySo(KeyCode key)
        {
            Assert.Equal(Loc.Get("not_in_game"), Say(new Board(null), key));
            Assert.Null(InfoPanel.Current);
        }

        [Fact]
        public void OtherLettersAndControlAreLeftToTheRestOfTheMod()
        {
            FakeGame.Start();
            var board = new Board(null);
            Assert.False(board.HandleKey(KeyCode.M, false, false));
            Assert.False(board.HandleKey(KeyCode.S, false, true));
            Assert.Empty(Spoken);
        }

        [Fact]
        public void EscapePressesTheBoardsPauseButton()
        {
            FakeGame.Start();
            CUIScreen hud = FakeGame.Hud(Unity, EActionType.AT_Wait);
            GameObject pause = Unity.Object("Button_Pause", UnityObj.GameObjectOf(hud));
            Navigator.SetContext(new Board(null), announce: false);
            AccessController.InjectKey(KeyCode.Escape, false, false);
            Assert.Same(pause, Unity.Clicked.Single());
        }

        [Fact]
        public void EscapeOutsideAGameSaysSo()
        {
            var board = new Board(null);
            Assert.True(board.Back());
            Assert.Equal(Loc.Get("not_in_game"), LastSpoken);
        }

        [Fact]
        public void EListsYourEquipmentAndEAgainClosesTheList()
        {
            FakeGame.Start();
            Navigator.SetContext(new Board(null), announce: false);
            AccessController.InjectKey(KeyCode.E, false, false);
            Assert.NotNull(InfoPanel.Current);
            Assert.StartsWith(Loc.Get("panel_equipment"), LastSpoken);
            Assert.Equal(Loc.Get("eq_none"), Navigator.Focused.Speak());
            AccessController.InjectKey(KeyCode.E, false, false);
            Assert.Null(InfoPanel.Current);
            Assert.IsType<Board>(Navigator.Context);
        }

        [Fact]
        public void LListsTheGameLogFromTheNewestAndLAgainClosesIt()
        {
            FakeGame.Start();
            GameLog.Add("You meet a Zombie.");
            GameLog.Add("You shoot it.");
            Navigator.SetContext(new Board(null), announce: false);
            AccessController.InjectKey(KeyCode.L, false, false);
            Assert.Equal("You shoot it.", Navigator.Focused.Speak());
            AccessController.InjectKey(KeyCode.L, false, false);
            Assert.Null(InfoPanel.Current);
        }

        [Fact]
        public void AnEmptyLogSaysNothingHasHappened()
        {
            Assert.Equal(Loc.Get("log_empty"), Board.LogList().Single().Speak());
        }

        [Fact]
        public void TheEquipmentListHasAnItemForEachCardYouCarry()
        {
            CGame game = FakeGame.Start();
            FakeGame.Equipment(new StatsEquipmentType { Code = "M", Name = "Medical" });
            FakeGame.Texts("Item_MediKit_Name", "Medi Kit");
            var kit = new WeaponInfo(new StatsObject { Name = "Item_MediKit_Name", Code = "M", Uses = 2 });
            game.mpPlayer.mpEquipment = new List<WeaponInfo> { kit };
            List<NavItem> items = Board.EquipmentList();
            Assert.Single(items);
            Assert.StartsWith("Medi Kit, ", items[0].Speak());
            Assert.Equal(CardText.EquipmentFull(kit, false), items[0].Details());
        }

        [Fact]
        public void ShiftEOpensTheEquipmentCardsScreenOnlyWhenItsButtonWorks()
        {
            FakeGame.Start();
            CUIScreen hud = FakeGame.Hud(Unity);
            var board = new Board(null);
            Say(board, KeyCode.E, shift: true);
            Assert.Equal(Loc.Get("item_equipment_screen") + ", " + Loc.Get("state_unavailable"), LastSpoken);
            Assert.Equal(new[] { Cue.Unavailable }, Cues);
            Assert.Empty(Unity.Clicked);
            Unity.Grey(hud.mpEquipmentScreenButton, false);
            Assert.True(board.HandleKey(KeyCode.E, true, false));
            Assert.Same(hud.mpEquipmentScreenButton, Unity.Clicked.Single());
        }

        [Fact]
        public void TheBoardsF1NamesEachKeyOnce()
        {
            FakeGame.Start();
            FakeGame.Hud(Unity, EActionType.AT_Wait);
            Navigator.SetContext(new Board(null), announce: false);
            string text = KeyHelp.ScreenText(Navigator.Context, Navigator.Items);
            Assert.Single(text.Split('\n', '.').Where(l => l.Contains("Page Up")));
            Assert.Contains("Shift+Tab", text);
            Assert.Contains("Another letter", text);
        }

        private string Say(Board board, KeyCode key, bool shift = false)
        {
            TakeSpeech();
            Assert.True(board.HandleKey(key, shift, false));
            return LastSpoken;
        }
    }
}
