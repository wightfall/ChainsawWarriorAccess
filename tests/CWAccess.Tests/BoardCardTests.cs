using System.Collections.Generic;
using CWAccess.Audio;
using CWAccess.Game;
using CWAccess.Patches;
using UnityEngine;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The house card on the board: F turns it over only when the game waits for that, and C and the card line say what a
    /// sighted player sees: the room while the card is face down, then the card, the other enemies and the combat round.
    /// </summary>
    public class BoardCardTests : ModTest
    {
        [Fact]
        public void TheCardCanBeTurnedOverOnlyWhileTheGameWaitsForIt()
        {
            Assert.False(Board.CanTurnCard);
            CGame game = FakeGame.Start();
            GameObject card = Unity.Object("Card");
            game.mpHouseCard = Unity.Add<HouseCard>(card);
            game.meGameState = EGameState.GS_Responce;
            Assert.False(Board.CanTurnCard);
            game.meGameState = EGameState.GS_PreAction;
            Assert.True(Board.CanTurnCard);
            Unity.Hide(card);
            Assert.False(Board.CanTurnCard);
        }

        [Fact]
        public void FWhenTheCardCannotBeTurnedSaysSoWithTheUnavailableSound()
        {
            CGame game = FakeGame.Start();
            game.meGameState = EGameState.GS_Responce;
            Assert.True(new Board(null).HandleKey(KeyCode.F, false, false));
            Assert.Equal(Loc.Get("cannot_turn"), LastSpoken);
            Assert.Equal(new[] { Cue.Unavailable }, Cues);
            Assert.Equal(EGameState.GS_Responce, game.meGameState);
        }

        [Fact]
        public void AFaceDownCardIsDescribedByItsRoom()
        {
            CGame game = FakeGame.Start();
            game.mpCurrentCard = new StatsEnemy { Class = "Enemy", Name = "Enemy_Zombie_Name", CardBack = "Lab" };
            string room = CardText.Room(game.mpCurrentCard);
            Assert.Equal(room, Board.CardSummary());
            Assert.Equal(TextUtil.Join(room, Loc.Get("card_face_down")), Board.CardDetails());
        }

        [Fact]
        public void ATurnedCardIsDescribedByWhatIsOnItAndTheRound()
        {
            CGame game = FakeGame.Start();
            FakeGame.Texts("Enemy_Zombie_Name", "Zombie", "Enemy_Zombie_Text", "Slow but strong.");
            var zombie = new StatsEnemy { Class = "Enemy", Name = "Enemy_Zombie_Name", Rating = 5, CardText = "Enemy_Zombie_Text", CardBack = "Lab" };
            game.mpCurrentCard = zombie;
            game.mnRound = 2;
            FlipCardPatch.Flipped = true;
            Assert.Equal(CardText.Short(zombie), Board.CardSummary());
            string details = Board.CardDetails();
            Assert.StartsWith(CardText.Room(zombie), details);
            Assert.Contains("Slow but strong.", details);
            // Two rounds fought: this is the third.
            Assert.EndsWith(Loc.Get("card_round", 3), details);
            Assert.DoesNotContain(Loc.Get("card_also_here", string.Empty).Trim(), details);
            game.mnRound = 0;
            Assert.EndsWith(Loc.Get("card_round", 1), Board.CardDetails());
        }

        [Fact]
        public void ACardWithoutAnEnemyHasNoCombatRound()
        {
            CGame game = FakeGame.Start();
            game.mpCurrentCard = new StatsTrap { Class = "Trap", Name = "Trap_Chasm_Name" };
            FlipCardPatch.Flipped = true;
            Assert.DoesNotContain(Loc.Get("card_round", 1), Board.CardDetails());
        }

        [Fact]
        public void SeveralEnemiesAreCountedAndTheOthersNamed()
        {
            CGame game = FakeGame.Start();
            FakeGame.Texts("Enemy_Zombie_Name", "Zombie", "Enemy_RatPack_Name", "Rat-Pack");
            var first = new StatsEnemy { Class = "Enemy", Name = "Enemy_Zombie_Name", Rating = 5 };
            var second = new StatsEnemy { Class = "Enemy", Name = "Enemy_RatPack_Name", Rating = 3 };
            var third = new StatsEnemy { Class = "Enemy", Name = "Enemy_Zombie_Name", Rating = 4 };
            game.mpCurrentCard = first;
            game.mpCurrentCombat = second;
            game.mlCurrentCombat = new List<StatsCardBase> { first, second, third };
            FlipCardPatch.Flipped = true;
            Assert.Equal(TextUtil.Join(CardText.Short(second), Loc.Get("card_enemies_left", 3)), Board.CardSummary());
            Assert.Contains(Loc.Get("card_also_here", CardText.Short(first) + "; " + CardText.Short(third)), Board.CardDetails());
        }

        [Fact]
        public void WithoutACardTheBoardSaysThereIsNone()
        {
            FakeGame.Start();
            Assert.Equal(Loc.Get("card_none"), Board.CardSummary());
            Assert.Equal(Loc.Get("card_none"), Board.CardDetails());
            Assert.Equal(Board.CardDetails(), SayKey(KeyCode.C));
        }

        private string SayKey(KeyCode key)
        {
            TakeSpeech();
            Assert.True(new Board(null).HandleKey(key, false, false));
            return LastSpoken;
        }
    }
}
