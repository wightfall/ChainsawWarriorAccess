using System.Collections.Generic;
using CWAccess.Game;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// What S, W, H, T, N and P say on the game board: wounds, endurance, fighting values, the skill (only once it is
    /// known), the time left, the deck and the points.
    /// </summary>
    public class StatusTextTests : ModTest
    {
        public StatusTextTests()
        {
            Loc.Use("en");
        }

        /// <summary>A game on the board with a rolled player.</summary>
        private static CGame Playing()
        {
            CGame game = FakeGame.Start();
            game.meGameState = EGameState.GS_PreAction;
            PlayerStats p = game.mpPlayer;
            p.mnWounds = 9;
            p.mnWoundsMax = 12;
            p.mnEndurance = 20;
            p.mnPoison = 2;
            p.mnHtH = 10;
            p.mnMarksman = 1;
            p.mnReflex = 9;
            p.mnEquipmentPoints = 3;
            p.mnCurrentTime = 61;
            p.meSkill = ESkillType.ST_Climbing;
            p.meDifficulty = EGameDifficulty.GD_Medium;
            return game;
        }

        /// <summary>A new game in character creation (the stats of PlayerStats.CreatePlayer, the skill sixth).</summary>
        private static CGame Creating(EGameState state, int statVar)
        {
            CGame game = FakeGame.Start();
            game.meGameState = state;
            game.mnStatVar = statVar;
            var stats = new List<Dictionary<string, string>>();
            foreach (string v in new[] { "Endurance", "InitialWoundsMax", "HtH", "InitialMarksman", "Reflex", "InitialSkill", "EquipmentPoints" })
            {
                stats.Add(new Dictionary<string, string> { ["var"] = v });
            }
            game.mpPlayer.mlStats = stats;
            return game;
        }

        [Theory]
        [InlineData(120, "60:00 left")]
        [InlineData(101, "50:30 left")]
        [InlineData(61, "30:30 left")]
        [InlineData(60, "30:00 left, night")]
        [InlineData(1, "0:30 left, night")]
        [InlineData(0, "0:00 left, night")]
        public void TheTimeLeftIsMinutesAndSecondsAndSaysWhenItIsNight(int ticks, string text)
        {
            Assert.Equal(text, Status.TimeText(ticks));
        }

        [Fact]
        public void TheClockNeverGoesBelowZero()
        {
            Assert.Equal("0:00", Status.ClockText(-3));
            Assert.Equal("30:00", Status.ClockText(60));
        }

        [Fact]
        public void WoundsEnduranceAndFightingValuesAreSaid()
        {
            CGame game = Playing();
            game.mnHtHModifier = -1;
            Assert.Equal("Wounds 9 of 12", Status.Wounds());
            Assert.Equal("Endurance 20, venom 2, radiation 0", Status.Endurance());
            Assert.Equal("Hand-to-hand 10 (-1 this fight). Marksmanship +1. Reflexes 9", Status.Fighting());
            Assert.Equal("Equipment points 3", Status.Points());
        }

        [Fact]
        public void TheSkillHasTheGamesNameOrTheModsOwn()
        {
            Playing();
            Assert.Equal("Skill: Climbing", Status.Skill());
            FakeGame.Texts("ST_Climbing", "climbing");
            Assert.Equal("Skill: climbing", Status.Skill());
        }

        [Fact]
        public void TheSkillIsNotSaidBeforeItIsRolled()
        {
            // The first stat was just rolled: the skill is still the default value (Marksman).
            Creating(EGameState.GS_RollEnd, 1);
            Assert.Equal(Loc.Get("stat_skill_none"), Status.Skill());
            Assert.False(Status.SkillKnown(G.Game));
            // The skill is being rolled: the dice are still turning.
            Creating(EGameState.GS_StatRolls, 5);
            Assert.Equal(Loc.Get("stat_skill_none"), Status.Skill());
        }

        [Fact]
        public void TheSkillIsSaidOnceRolled()
        {
            CGame game = Creating(EGameState.GS_RollEnd, 6);
            game.mpPlayer.meSkill = ESkillType.ST_Hiding;
            Assert.Equal("Skill: Hiding", Status.Skill());
            Creating(EGameState.GS_StatEquipment, 7);
            Assert.True(Status.SkillKnown(G.Game));
        }

        [Fact]
        public void ALoadedGameKnowsItsSkill()
        {
            // A loaded game has no list of rolls and starts before its first card.
            CGame game = FakeGame.Start();
            game.mpPlayer.meSkill = ESkillType.ST_Marksman;
            Assert.Equal("Skill: Marksman", Status.Skill());
        }

        [Fact]
        public void TheSummaryHasEverythingAndTheDifficulty()
        {
            Playing();
            Assert.Equal("Wounds 9 of 12. Endurance 20, venom 2, radiation 0. Hand-to-hand 10. Marksmanship +1. Reflexes 9. Skill: Climbing. 30:30 left. Equipment points 3. Difficulty: Medium",
                Status.Summary());
        }

        [Fact]
        public void TheSummaryOutsideAGameSaysSo()
        {
            Assert.Equal(Loc.Get("not_in_game"), Status.Summary());
        }

        [Fact]
        public void TheDeckSaysTheCardAndTheWayOut()
        {
            CGame game = Playing();
            Assert.Equal(string.Empty, Status.Deck());
            game.mlCurrentDiscard = new List<StatsCardBase> { null, null };
            game.mlCurrentDeck = new List<StatsCardBase> { null, null, null };
            game.mpPlayer.mnExitRounds = -1;
            Assert.Equal("deck one, card 3 of 5", Status.Deck());
            game.mpPlayer.mbSecondDeck = true;
            game.mpPlayer.mnExitRounds = 2;
            game.mpPlayer.mnBypassRounds = 4;
            Assert.Equal("deck two, card 3 of 5. Escaping the building: 3 cards to go. Secret passage: 4 cards can be bypassed", Status.Deck());
        }
    }
}
