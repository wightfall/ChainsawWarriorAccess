using System;
using System.IO;
using CWAccess.Game;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The names the choices of the board are said by. Where the game gives several choices the same button text ("Next",
    /// "Use Item", "Roll") or a text that does not say what happens ("HtH"), the player hears a name that does, and a choice
    /// that does different things is named by what it does now. The other choices keep the game's button text.
    /// </summary>
    public class ChoiceNameTests : ModTest
    {
        [Fact]
        public void ChoicesWithAnUnclearButtonTextAreSaidByWhatTheyDo()
        {
            FakeGame.Start();
            FakeGame.Texts("PlayerAction_HtH", "HtH", "PlayerAction_EndTurn", "Next", "PlayerAction_MeleeTool", "Use Item",
                "PlayerAction_TrapTool", "Use Item", "PlayerAction_Roll", "Roll");
            Assert.Equal(Loc.Get("choice_AT_Melee"), G.ActionName(EActionType.AT_Melee));
            Assert.Equal(Loc.Get("choice_AT_EndTurn"), G.ActionName(EActionType.AT_EndTurn));
            Assert.Equal(Loc.Get("choice_AT_SelectEnemy"), G.ActionName(EActionType.AT_SelectEnemy));
            Assert.Equal(Loc.Get("choice_AT_MeleeTool"), G.ActionName(EActionType.AT_MeleeTool));
            Assert.Equal(Loc.Get("choice_AT_TrapTool"), G.ActionName(EActionType.AT_TrapTool));
            Assert.Equal(Loc.Get("choice_AT_StartReflex"), G.ActionName(EActionType.AT_StartReflex));
            Assert.Equal("Hand-to-hand", G.ActionName(EActionType.AT_Melee));
        }

        [Fact]
        public void ClearButtonTextsAreKept()
        {
            FakeGame.Start();
            FakeGame.Texts("PlayerAction_Escape", "Escape", "PlayerAction_LuckyShot", "Lucky Shot", "PlayerAction_Retrace", "Back Track");
            Assert.Equal("Escape", G.ActionName(EActionType.AT_Escape));
            Assert.Equal("Lucky Shot", G.ActionName(EActionType.AT_Lucky));
            Assert.Equal("Back Track", G.ActionName(EActionType.AT_Retrace));
        }

        /// <summary>
        /// The player's strings.txt renames a choice as the README says ("action_AT_Ranged = Fire"), also one the mod has a
        /// name of its own for; what a choice does only sometimes ("Face the trap") keeps its name.
        /// </summary>
        [Fact]
        public void ThePlayersStringsFileRenamesAChoice()
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                File.WriteAllText(Path.Combine(dir, "strings.txt"), "action_AT_Ranged = Fire\naction_AT_Melee = Fists\naction_AT_Continue = Onwards\n");
                CGame game = FakeGame.Start();
                FakeGame.Texts("PlayerAction_Shoot", "Shoot", "PlayerAction_HtH", "HtH");
                Loc.Init(dir, "en");
                Assert.Equal("Fire", G.ActionName(EActionType.AT_Ranged));
                Assert.Equal("Fists", G.ActionName(EActionType.AT_Melee));
                Assert.Equal(Loc.Get("choice_AT_EndTurn"), G.ActionName(EActionType.AT_EndTurn));
                Assert.Equal("Onwards", G.ActionName(EActionType.AT_Continue));
                game.mpCurrentCard = new StatsTrap { Class = "Trap" };
                Assert.Equal(Loc.Get("choice_AT_Continue_trap"), G.ActionName(EActionType.AT_Continue));
            }
            finally
            {
                Loc.Init(null, "en");
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void GoingOnIsSaidByWhatItMeansNow()
        {
            CGame game = FakeGame.Start();
            game.meGameState = EGameState.GS_Responce;
            game.mpCurrentCard = new StatsTrap { Class = "Trap" };
            Assert.Equal(Loc.Get("choice_AT_Continue_trap"), G.ActionName(EActionType.AT_Continue));
            game.mpCurrentCard = new StatsCardBase { Class = "Other" };
            Assert.Equal(Loc.Get("choice_AT_Continue"), G.ActionName(EActionType.AT_Continue));
            // After a draw in hand-to-hand: the Lucky Shot is the other choice.
            game.meGameState = EGameState.GS_ResponceLucky;
            game.mpCurrentCombat = new StatsEnemy { Class = "Enemy" };
            Assert.Equal(Loc.Get("choice_AT_Continue_lucky"), G.ActionName(EActionType.AT_Continue));
        }

        [Fact]
        public void TheButtonThatBeginsTheMissionTakesYouBackInAfterEscapingTheBuilding()
        {
            CGame game = FakeGame.Start();
            game.meGameState = EGameState.GS_InitEnd;
            Assert.Equal(Loc.Get("choice_AT_InitEnd"), G.ActionName(EActionType.AT_InitEnd));
            game.meGameState = EGameState.GS_ExitBuilding;
            Assert.Equal(Loc.Get("choice_AT_InitEnd_return"), G.ActionName(EActionType.AT_InitEnd));
            game.meGameState = EGameState.GS_EnterBuilding;
            Assert.Equal(Loc.Get("choice_AT_InitEnd_return"), G.ActionName(EActionType.AT_InitEnd));
        }

        [Fact]
        public void ConfirmAtTheStartOfANewGameBeginsCharacterCreation()
        {
            CGame game = FakeGame.Start();
            FakeGame.Texts("PlayerAction_Confirm", "Confirm");
            game.meGameState = EGameState.GS_Initialise;
            Assert.Equal(Loc.Get("choice_AT_RollEnd_start"), G.ActionName(EActionType.AT_RollEnd));
            game.meGameState = EGameState.GS_RollEnd;
            Assert.Equal("Confirm", G.ActionName(EActionType.AT_RollEnd));
        }

        [Fact]
        public void OutsideAGameEveryChoiceHasItsUsualName()
        {
            FakeGame.Texts("PlayerAction_Confirm", "Confirm");
            Assert.Equal(Loc.Get("choice_AT_Continue"), G.ActionName(EActionType.AT_Continue));
            Assert.Equal("Confirm", G.ActionName(EActionType.AT_RollEnd));
        }

        [Fact]
        public void EveryChoiceOfTheGameHasAName()
        {
            // No game texts at all: a choice is never said as nothing.
            FakeGame.Start();
            foreach (EActionType a in Enum.GetValues(typeof(EActionType)))
            {
                if (a == EActionType.AT_None || a == EActionType.AT_NumActions) continue;
                Assert.False(string.IsNullOrEmpty(G.ActionName(a)), a + " has no name");
            }
            // The game's table has no text for this one.
            Assert.Equal("Stat End", G.ActionName(EActionType.AT_StatEnd));
        }

        [Fact]
        public void TheNamesAreSaidInTheModsLanguage()
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                Directory.CreateDirectory(Path.Combine(dir, "Languages"));
                File.Copy(TestPaths.Thai, Path.Combine(dir, "Languages", "th.txt"));
                Loc.Init(dir, "th");
                FakeGame.Start();
                Assert.Equal("การ์ดใบถัดไป", G.ActionName(EActionType.AT_EndTurn));
                Assert.Equal("ใช้ไอเท็มกับกับดัก", G.ActionName(EActionType.AT_TrapTool));
            }
            finally
            {
                Loc.Use("en");
                Directory.Delete(dir, true);
            }
        }
    }
}
