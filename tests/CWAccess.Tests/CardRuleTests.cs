using CWAccess.Screens;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The rules of the card screens, as the game has them: what the shop refuses and why, which tab Left and Right go
    /// to, which question a picker really asks, and which choices take a second Enter.
    /// </summary>
    public class CardRuleTests
    {
        /// <summary>The shop takes a card it can afford and the player can carry.</summary>
        [Fact]
        public void AnAffordableCardIsTaken()
        {
            Assert.Null(CardRules.BuyRefusal("D", false, total: 2, guns: 0, heavies: 0, pointBased: true, selectedCost: 3, cost: 1, points: 4));
        }

        /// <summary>Each refusal has its reason, checked in the game's order.</summary>
        [Theory]
        [InlineData("S", false, 0, 0, 0, 0, 1, 10, "buy_special")]
        [InlineData("S", true, 0, 0, 0, 0, 1, 10, "buy_special")]
        [InlineData("D", false, 13, 1, 1, 0, 1, 0, "buy_full")]
        [InlineData("G", false, 3, 1, 0, 0, 2, 10, "buy_one_gun")]
        [InlineData("W", false, 3, 0, 1, 0, 3, 10, "buy_one_heavy")]
        [InlineData("C", false, 3, 0, 0, 9, 2, 10, "buy_no_points")]
        public void ARefusedCardSaysWhy(string code, bool selected, int total, int guns, int heavies, int selectedCost, int cost, int points, string why)
        {
            Assert.Equal(why, CardRules.BuyRefusal(code, selected, total, guns, heavies, true, selectedCost, cost, points));
        }

        /// <summary>A selected card can always be put back, even with 13 cards or no points left.</summary>
        [Fact]
        public void ASelectedCardCanAlwaysBePutBack()
        {
            Assert.Null(CardRules.BuyRefusal("G", true, total: 13, guns: 1, heavies: 1, pointBased: true, selectedCost: 99, cost: 2, points: 0));
        }

        /// <summary>At a dump nothing costs points: only the number of cards and the one gun rule count.</summary>
        [Fact]
        public void AtADumpPointsDoNotCount()
        {
            Assert.Null(CardRules.BuyRefusal("C", false, total: 5, guns: 0, heavies: 0, pointBased: false, selectedCost: 50, cost: 1, points: 0));
            Assert.Equal("buy_one_gun", CardRules.BuyRefusal("G", false, 5, 1, 0, false, 0, 2, 0));
        }

        /// <summary>Left and Right go round the six tabs; from "every kind" Right goes to the first, Left to the last.</summary>
        [Theory]
        [InlineData(0, 1, 1)]
        [InlineData(5, 1, 0)]
        [InlineData(0, -1, 5)]
        [InlineData(-1, 1, 0)]
        [InlineData(-1, -1, 5)]
        public void TabsGoRound(int current, int dir, int next)
        {
            Assert.Equal(next, CardRules.NextTab(current, dir, 6));
        }

        [Fact]
        public void NoTabsGoNowhere()
        {
            Assert.Equal(-1, CardRules.NextTab(0, 1, 0));
        }

        /// <summary>The picker says the question really asked where the game leaves an old or wrong one on screen.</summary>
        [Theory]
        [InlineData(EGameState.GS_AttachCATS, false, "Cats")]
        [InlineData(EGameState.GS_RestReload, false, "Reload")]
        [InlineData(EGameState.GS_RestReload, true, "Reload")]
        [InlineData(EGameState.GS_EndCard, true, "Item")]
        [InlineData(EGameState.GS_Ranged, false, "OnScreen")]
        [InlineData(EGameState.GS_LoseEquipment, false, "OnScreen")]
        public void ThePickersQuestionIsTheCurrentOne(EGameState state, bool showsCats, string asked)
        {
            Assert.Equal(asked, CardRules.WhatIsAsked(state, showsCats).ToString());
        }

        /// <summary>Only choices that cannot be undone take a second Enter: discarding, and ending the Remote Camera's look.</summary>
        [Fact]
        public void OnlyChoicesThatCannotBeUndoneTakeASecondEnter()
        {
            Assert.True(CardRules.PickNeedsConfirm(EGameState.GS_LoseEquipment));
            Assert.False(CardRules.PickNeedsConfirm(EGameState.GS_Ranged));
            Assert.False(CardRules.PickNeedsConfirm(EGameState.GS_Item));
            Assert.True(CardRules.CardPickNeedsConfirm(setsEnemy: false));
            Assert.False(CardRules.CardPickNeedsConfirm(setsEnemy: true));
        }

        /// <summary>The enemy picker's highlight is on the card the focus is on, else on the selected card.</summary>
        [Fact]
        public void TheHighlightFollowsTheFocus()
        {
            var a = new StatsEnemy();
            var b = new StatsEnemy();
            Assert.Same(b, CardRules.HighlightTarget(b, a));
            Assert.Same(a, CardRules.HighlightTarget(null, a));
            Assert.Null(CardRules.HighlightTarget(null, null));
        }
    }
}
