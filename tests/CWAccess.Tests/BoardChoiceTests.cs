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
    /// The choices of the game board: the player hears them listed with their numbers, a number key presses the right
    /// button (or says there is no such choice), the focus goes to new choices without a word, and I says what a choice does.
    /// </summary>
    public class BoardChoiceTests : ModTest
    {
        [Fact]
        public void TheBoardIsTheMessageTheChoicesTheCardTheStatusAndTheButtonsInThatOrder()
        {
            FakeGame.Start();
            CUIScreen hud = FakeGame.Hud(Unity, EActionType.AT_Ranged, EActionType.AT_None, EActionType.AT_Escape);
            List<NavItem> items = new Board(null).Build();
            Assert.Equal(new[] { "message", "action0AT_Ranged", "action2AT_Escape", "card", "status", "equipment", "pause" }, items.Select(i => i.Key));
            // Page Up / Page Down go from part to part.
            Assert.Equal(new[] { "message", "choices", "choices", "card", "status", "buttons", "buttons" }, items.Select(i => i.Group));
            Assert.Same(FakeGame.Buttons(hud)[2], items[2].Go);
            Assert.Equal(Loc.Get("item_equipment_screen") + ", " + Loc.Get("state_unavailable"), items[5].Speak());
        }

        [Fact]
        public void OutsideAGameTheBoardHasNothingToList()
        {
            Assert.Empty(new Board(null).Build());
            Assert.Equal(string.Empty, Board.ActionsSummary());
        }

        [Fact]
        public void ACardWaitingToBeTurnedOverIsTheFirstChoiceAndHasTheFocus()
        {
            CGame game = FakeGame.Start();
            FakeGame.Hud(Unity, EActionType.AT_Item);
            game.mpHouseCard = Unity.Add<HouseCard>(Unity.Object("Card"));
            game.meGameState = EGameState.GS_PreAction;
            var board = new Board(null);
            List<NavItem> items = board.Build();
            Assert.Equal("turn", items[1].Key);
            Assert.Equal(1, board.InitialFocus(items));
            Assert.Equal(Loc.Get("choices", Loc.Get("choice_turn_card") + ", 1 " + Loc.Get("choice_AT_Item")), Board.ActionsSummary());
        }

        [Fact]
        public void TheChoicesAreSaidWithTheNumbersThatPressThem()
        {
            FakeGame.Start();
            FakeGame.Texts("PlayerAction_Shoot", "Shoot", "PlayerAction_Escape", "Escape");
            FakeGame.Hud(Unity, EActionType.AT_Ranged, EActionType.AT_None, EActionType.AT_Escape);
            Assert.Equal(Loc.Get("choices", "1 Shoot, 3 Escape"), Board.ActionsSummary());
        }

        [Fact]
        public void ANumberKeyPressesTheButtonOfItsChoice()
        {
            FakeGame.Start();
            CUIScreen hud = FakeGame.Hud(Unity, EActionType.AT_Ranged, EActionType.AT_Melee);
            var board = new Board(null);
            Navigator.SetContext(board, announce: false);
            Assert.True(board.HandleKey(KeyCode.Alpha2, false, false));
            Assert.True(board.HandleKey(KeyCode.Keypad1, false, false));
            Assert.Equal(2, Unity.Clicked.Count);
            Assert.Same(FakeGame.Buttons(hud)[1], Unity.Clicked[0]);
            Assert.Same(FakeGame.Buttons(hud)[0], Unity.Clicked[1]);
        }

        [Fact]
        public void ANumberWithoutAChoiceSaysSoWithTheUnavailableSound()
        {
            FakeGame.Start();
            FakeGame.Hud(Unity, EActionType.AT_Ranged);
            var board = new Board(null);
            Navigator.SetContext(board, announce: false);
            TakeSpeech();
            Assert.True(board.HandleKey(KeyCode.Alpha3, false, false));
            Assert.Empty(Unity.Clicked);
            Assert.Equal(Loc.Get("no_action", 3), LastSpoken);
            Assert.Equal(new[] { Cue.Unavailable }, Cues);
        }

        [Fact]
        public void AChoiceWhoseButtonIsNotThereYetIsNotPressed()
        {
            FakeGame.Start();
            CUIScreen hud = FakeGame.Hud(Unity, EActionType.AT_Ranged, EActionType.AT_Melee);
            // A board still being made: the second choice is known before its button.
            FakeGame.SetField(hud, "mpButtons", new[] { FakeGame.Buttons(hud)[0] });
            Board.DoAction(1);
            Assert.Empty(Unity.Clicked);
            Assert.Equal(Loc.Get("no_action", 2), LastSpoken);
            Board.DoAction(7);
            Assert.Equal(Loc.Get("no_action", 8), LastSpoken);
        }

        [Fact]
        public void NewChoicesPutTheFocusOnTheFirstOfThemWithoutAWord()
        {
            FakeGame.Start();
            CUIScreen hud = FakeGame.Hud(Unity, EActionType.AT_Ranged);
            Navigator.SetContext(new Board(null), announce: false);
            Navigator.FocusKey("status", speak: false);
            FakeGame.Actions(hud, EActionType.AT_None, EActionType.AT_Wait);
            TakeSpeech();
            Board.OnActionsChanged();
            Assert.Equal("action1AT_Wait", Navigator.Focused.Key);
            Assert.Empty(Spoken);
        }

        [Fact]
        public void NewChoicesLeaveTheFocusOfAListOpenOverTheBoard()
        {
            FakeGame.Start();
            CUIScreen hud = FakeGame.Hud(Unity, EActionType.AT_Ranged);
            Navigator.SetContext(new Board(null), announce: false);
            InfoPanel.Open("List", new List<NavItem> { NavItem.Label("a", () => "A"), NavItem.Label("b", () => "B") });
            Navigator.FocusKey("b", speak: false);
            FakeGame.Actions(hud, EActionType.AT_Wait);
            Board.OnActionsChanged();
            Assert.Equal("b", Navigator.Focused.Key);
        }

        [Fact]
        public void IOnAChoiceSaysWhatItDoes()
        {
            FakeGame.Start();
            FakeGame.Hud(Unity, EActionType.AT_Wait);
            Navigator.SetContext(new Board(null), announce: false);
            Assert.Equal("action0AT_Wait", Navigator.Focused.Key);
            TakeSpeech();
            Navigator.Details();
            Assert.Equal(Loc.Get("actionhelp_AT_Wait"), LastSpoken);
        }

        [Fact]
        public void TheChoicesAreSaidAgainWithA()
        {
            FakeGame.Start();
            FakeGame.Texts("PlayerAction_Wait", "Wait");
            FakeGame.Hud(Unity, EActionType.AT_Wait);
            var board = new Board(null);
            Assert.True(board.HandleKey(KeyCode.A, false, false));
            Assert.Equal(Loc.Get("choices", "1 Wait"), LastSpoken);
            FakeGame.Actions(G.Hud);
            board.HandleKey(KeyCode.A, false, false);
            Assert.Equal(Loc.Get("no_choices"), LastSpoken);
        }
    }
}
