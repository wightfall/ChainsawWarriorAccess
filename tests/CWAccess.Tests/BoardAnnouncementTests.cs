using CWAccess.Game;
using CWAccess.Nav;
using CWAccess.Patches;
using UnityEngine;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// What the board says by itself: on return from a menu the message and choices again (unless just said or switched
    /// off), the hint to turn the card over when the game starts waiting for it, and the message box read line by line.
    /// </summary>
    public class BoardAnnouncementTests : ModTest
    {
        [Fact]
        public void ReturningToTheBoardRepeatsTheMessageAndTheChoices()
        {
            FakeGame.Start();
            FakeGame.Texts("PlayerAction_Wait", "Wait");
            FakeGame.Hud(Unity, EActionType.AT_Wait);
            Message("A Zombie attacks.");
            string intro = new Board(null).Intro();
            Assert.Equal(TextUtil.Join("A Zombie attacks.", Loc.Get("choices", "1 Wait")), intro);
        }

        [Fact]
        public void AMessageSaidAMomentAgoIsNotRepeated()
        {
            FakeGame.Start();
            FakeGame.Hud(Unity, EActionType.AT_Wait);
            Message("A Zombie attacks.");
            MessageBoxPatch.LastTime = Now - 1f;
            Assert.DoesNotContain("A Zombie attacks.", new Board(null).Intro());
        }

        [Fact]
        public void TheMessageIsNotRepeatedWhenTheSettingIsOff()
        {
            FakeGame.Start();
            FakeGame.Hud(Unity, EActionType.AT_Wait);
            Message("A Zombie attacks.");
            Settings.RepeatMessageOnReturn.Value = false;
            Assert.DoesNotContain("A Zombie attacks.", new Board(null).Intro());
        }

        [Fact]
        public void TheMessageBoxIsReadLineByLineAndRByItself()
        {
            FakeGame.Start();
            CMessageBoxOverlay box = Message("Roll 7 or less.");
            FakeGame.SetField(box, "mpGeneral", Label("Reflexes 7"));
            Assert.Equal(TextUtil.Join("Roll 7 or less.", "Reflexes 7"), G.MessageText);
            TakeSpeech();
            new Board(null).HandleKey(KeyCode.R, false, false);
            Assert.Equal(G.MessageText, LastSpoken);
        }

        [Fact]
        public void BeforeTheGameMadeItsDialogsThereIsNoMessage()
        {
            Assert.Null(G.MessageBox);
            Assert.Equal(string.Empty, G.MessageText);
        }

        [Fact]
        public void TheTurnCardHintComesWhenTheGameStartsWaitingForTheCard()
        {
            CGame game = Waiting(EGameState.GS_Responce);
            Navigator.SetContext(new Board(null), announce: false);
            Navigator.Tick();
            Wait(2f);
            TakeSpeech();
            game.meGameState = EGameState.GS_PreAction;
            Navigator.Tick();
            Assert.Contains(Loc.Get("hint_turn_card"), Spoken);
            Assert.Equal("turn", Navigator.Focused.Key);
        }

        [Fact]
        public void NoHintRightAfterTheBoardOpened()
        {
            Waiting(EGameState.GS_PreAction);
            Navigator.SetContext(new Board(null), announce: false);
            Wait(0.5f);
            Navigator.Tick();
            Assert.DoesNotContain(Loc.Get("hint_turn_card"), Spoken);
        }

        [Fact]
        public void NoHintWhenTheSettingIsOff()
        {
            Settings.TurnCardHint.Value = false;
            CGame game = Waiting(EGameState.GS_Responce);
            Navigator.SetContext(new Board(null), announce: false);
            Navigator.Tick();
            Wait(2f);
            game.meGameState = EGameState.GS_PreAction;
            Navigator.Tick();
            Assert.DoesNotContain(Loc.Get("hint_turn_card"), Spoken);
            Assert.Equal("turn", Navigator.Focused.Key);
        }

        /// <summary>A game with a card on the board, in this state.</summary>
        private CGame Waiting(EGameState state)
        {
            CGame game = FakeGame.Start();
            FakeGame.Hud(Unity);
            game.mpHouseCard = Unity.Add<HouseCard>(Unity.Object("Card"));
            game.meGameState = state;
            return game;
        }

        /// <summary>The game's message box showing this text, as CMessageBoxOverlay.SetText leaves it.</summary>
        private CMessageBoxOverlay Message(string text)
        {
            GameObject go = FakeGame.Overlay(Unity, "MessageBox");
            CMessageBoxOverlay box = Unity.Add<CMessageBoxOverlay>(go);
            FakeGame.SetField(box, "mpModifier", Label(text));
            return box;
        }

        private UILabel Label(string text)
        {
            UILabel label = Unity.Add<UILabel>(Unity.Object("Text"));
            FakeGame.SetField(label, "mText", text);
            return label;
        }
    }
}
