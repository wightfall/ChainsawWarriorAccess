using System;
using System.Linq;
using CWAccess.Audio;
using CWAccess.Game;
using CWAccess.Patches;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The dice the player hears after each roll the game shows: each die, the total or the best of several tries, and
    /// what a modifier makes of it; a roll that stops with an error does not silence the rolls after it.
    /// </summary>
    public class DiceTextTests : ModTest
    {
        /// <summary>Runs one of the player's rolls through the patches as the game does: the dice shown, then the result.</summary>
        private static void PlayerRoll(int numRolls, int extra, int result, params int[] dice)
        {
            PlayerDicePatch.Prefix();
            foreach (int d in dice) DiceRollerPatch.Prefix(d);
            PlayerDicePatch.Postfix(numRolls, extra, true, result);
            PlayerDicePatch.Finalizer(null);
        }

        /// <summary>One die and a bonus: the die, then what the bonus makes of it.</summary>
        [Fact]
        public void ASingleDieWithABonusSaysTheDieAndWhatItMakes()
        {
            Assert.Equal("Dice: 4. Plus 18 makes 22.", Dice.PlayerText(new[] { 4 }, 1, 18, 22));
            Assert.Equal("Dice: 6.", Dice.PlayerText(new[] { 6 }, 1, 0, 6));
        }

        /// <summary>Several dice: each die and their total.</summary>
        [Fact]
        public void SeveralDiceSayEachDieAndTheirTotal()
        {
            Assert.Equal("Dice: 2 and 5, total 7.", Dice.PlayerText(new[] { 2, 5 }, 1, 0, 7));
            Assert.Equal("Dice: 1, 3 and 6, total 10. Plus 6 makes 16.", Dice.PlayerText(new[] { 1, 3, 6 }, 1, 6, 16));
        }

        /// <summary>Several tries of which the best counts (3x1d6+6 when a character is made): each try and the best.</summary>
        [Fact]
        public void SeveralTriesSayEachTryAndTheBest()
        {
            Assert.Equal("Rolls: 2, 6 and 1, best 6. Plus 6 makes 12.", Dice.PlayerText(new[] { 2, 6, 1 }, 3, 6, 12));
            Assert.Equal("Rolls: 3 and 4, best 4.", Dice.PlayerText(new[] { 3, 4 }, 2, 0, 4));
        }

        /// <summary>The enemy's roll gives its dice and their total (its rating is added in the message that follows).</summary>
        [Fact]
        public void TheEnemysRollSaysItsDiceAndTheirTotal()
        {
            Assert.Equal("Enemy dice: 3 and 5, total 8.", Dice.EnemyText(new[] { 3, 5 }, 0, 8));
        }

        /// <summary>Lists of dice are read as a sentence: "2, 6 and 1".</summary>
        [Fact]
        public void DiceAreListedAsASentence()
        {
            Assert.Equal(string.Empty, Dice.JoinValues(new int[0]));
            Assert.Equal("4", Dice.JoinValues(new[] { 4 }));
            Assert.Equal("1 and 2", Dice.JoinValues(new[] { 1, 2 }));
            Assert.Equal("2, 6 and 1", Dice.JoinValues(new[] { 2, 6, 1 }));
        }

        /// <summary>A roll is said, kept in the game log and heard as a cue once the game has shown its dice.</summary>
        [Fact]
        public void ARollIsSaidLoggedAndCuedAfterTheGameShowsItsDice()
        {
            PlayerRoll(1, 18, 22, 4);
            Assert.Equal("Dice: 4. Plus 18 makes 22.", LastSpoken);
            Assert.Equal("Dice: 4. Plus 18 makes 22.", Dice.LastRoll);
            Assert.Equal("Dice: 4. Plus 18 makes 22.", GameLog.Entries.Last());
            Assert.Equal(new[] { Cue.Dice }, Cues);
        }

        /// <summary>The dice setting silences the speech only: the roll is still logged and cued.</summary>
        [Fact]
        public void WithDiceOffARollIsOnlyLoggedAndCued()
        {
            Settings.AnnounceDice.Value = false;
            PlayerRoll(1, 0, 7, 3, 4);
            Assert.Empty(Spoken);
            Assert.Equal("Dice: 3 and 4, total 7.", GameLog.Entries.Last());
            Assert.Equal(new[] { Cue.Dice }, Cues);
        }

        /// <summary>A roll the game makes without showing dice is not said.</summary>
        [Fact]
        public void ARollTheGameDoesNotShowIsNotSaid()
        {
            PlayerDicePatch.Prefix();
            PlayerDicePatch.Postfix(1, 0, false, 3);
            Assert.Empty(Spoken);
            Assert.Empty(Cues);
        }

        /// <summary>The enemy's roll is said through its own patch.</summary>
        [Fact]
        public void TheEnemysRollIsSaid()
        {
            EnemyDicePatch.Prefix();
            DiceRollerPatch.Prefix(3);
            DiceRollerPatch.Prefix(5);
            EnemyDicePatch.Postfix(0, 8);
            EnemyDicePatch.Finalizer(null);
            Assert.Equal("Enemy dice: 3 and 5, total 8.", LastSpoken);
        }

        /// <summary>
        /// A roll that stops with an error is forgotten: the rolls after it are said, without its dice. (Before, the
        /// count of rolls under way stayed up and no roll was said again.)
        /// </summary>
        [Fact]
        public void ARollThatFailsDoesNotSilenceTheRollsAfterIt()
        {
            PlayerDicePatch.Prefix();
            DiceRollerPatch.Prefix(6);
            PlayerDicePatch.Finalizer(new InvalidOperationException("roll failed"));
            Assert.Equal(0, Dice.Depth);
            Assert.Empty(Spoken);

            PlayerRoll(1, 0, 2, 2);
            Assert.Equal(new[] { "Dice: 2." }, Spoken);
        }

        /// <summary>A roll inside another is said once, with all the dice, when the outer roll ends.</summary>
        [Fact]
        public void ARollInsideAnotherIsSaidWithTheOuterRoll()
        {
            EnemyDicePatch.Prefix();
            PlayerDicePatch.Prefix();
            DiceRollerPatch.Prefix(3);
            PlayerDicePatch.Postfix(1, 0, true, 3);
            PlayerDicePatch.Finalizer(null);
            Assert.Empty(Spoken);
            DiceRollerPatch.Prefix(5);
            EnemyDicePatch.Postfix(0, 8);
            EnemyDicePatch.Finalizer(null);
            Assert.Equal(new[] { "Enemy dice: 3 and 5, total 8." }, Spoken);
            Assert.Equal(0, Dice.Depth);
        }

        /// <summary>An inner roll that fails leaves the outer roll to be said when it ends.</summary>
        [Fact]
        public void AnInnerRollThatFailsLeavesTheOuterRollToBeSaid()
        {
            EnemyDicePatch.Prefix();
            PlayerDicePatch.Prefix();
            PlayerDicePatch.Finalizer(new InvalidOperationException("roll failed"));
            DiceRollerPatch.Prefix(4);
            DiceRollerPatch.Prefix(4);
            EnemyDicePatch.Postfix(0, 8);
            EnemyDicePatch.Finalizer(null);
            Assert.Equal(new[] { "Enemy dice: 4 and 4, total 8." }, Spoken);
            Assert.Equal(0, Dice.Depth);
        }
    }
}
