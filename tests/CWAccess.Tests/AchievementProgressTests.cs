using System.Linq;
using CWAccess.Game;
using CWAccess.Patches;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// Achievements Steam reports while playing: an unlocked one is said once with its name and description, progress is
    /// said once for each new number (unless switched off), and both go into the game log (L). Tests have no Steam: the
    /// names come from the mod's texts, then the game's own list, then the id.
    /// </summary>
    public class AchievementProgressTests : ModTest
    {
        public AchievementProgressTests()
        {
            Loc.Use("en");
        }

        [Fact]
        public void ProgressIsSaidAndLogged()
        {
            Achievements.Stored("ACHIEVEMENT_KILLS_ZOMBIE", 50, 200);
            Assert.Equal(new[] { "Achievement progress: Zombie Zapper, 50 of 200." }, Spoken);
            Assert.Equal("Achievement progress: Zombie Zapper, 50 of 200.", GameLog.Entries.Single());
        }

        [Fact]
        public void TheSameProgressReportedAgainIsSaidOnce()
        {
            // Each visit to the main menu adds a Steam listener, and every one of them passes Steam's report on.
            Achievements.Stored("ACHIEVEMENT_KILLS_ZOMBIE", 50, 200);
            Wait(1f);
            Achievements.Stored("ACHIEVEMENT_KILLS_ZOMBIE", 50, 200);
            Achievements.Stored("ACHIEVEMENT_KILLS_RAT", 25, 50);
            Wait(1f);
            Achievements.Stored("ACHIEVEMENT_KILLS_ZOMBIE", 50, 200);
            Assert.Equal(new[] { "Achievement progress: Zombie Zapper, 50 of 200.", "Achievement progress: Rat Remover, 25 of 50." }, Spoken);
            Assert.Equal(2, GameLog.Entries.Count);
            // New progress is said again.
            Achievements.Stored("ACHIEVEMENT_KILLS_ZOMBIE", 100, 200);
            Assert.Equal("Achievement progress: Zombie Zapper, 100 of 200.", LastSpoken);
        }

        [Fact]
        public void WithProgressSwitchedOffItIsOnlyLogged()
        {
            Settings.AnnounceAchievementProgress.Value = false;
            Achievements.Stored("ACHIEVEMENT_KILLS_TOTAL", 250, 1000);
            Assert.Empty(Spoken);
            Assert.Equal("Achievement progress: Monster Massacre, 250 of 1000.", GameLog.Entries.Single());
        }

        [Fact]
        public void AnUnlockedAchievementIsSaidOnceAndLogged()
        {
            Settings.AnnounceAchievementProgress.Value = false;
            Achievements.Stored("ACHIEVEMENT_FISTO", 0, 0);
            Wait(1f);
            Achievements.Stored("ACHIEVEMENT_FISTO", 0, 0);
            Achievements.Announce("ACHIEVEMENT_FISTO", "game");
            Assert.Equal(new[] { "Achievement unlocked: Fisto. Punch Darkness... Right in the face." }, Spoken);
            Assert.Equal("Achievement unlocked: Fisto. Punch Darkness... Right in the face.", GameLog.Entries.Single());
        }

        [Fact]
        public void AReportWithoutATargetIsNeitherProgressNorAnUnlock()
        {
            Achievements.Stored("ACHIEVEMENT_KILLS_ZOMBIE", 5, 0);
            Achievements.Stored(null, 5, 10);
            Achievements.Stored(string.Empty, 0, 0);
            Assert.Empty(Spoken);
            Assert.Empty(GameLog.Entries);
        }

        [Fact]
        public void AnAchievementOfTheGamesOwnListHasItsNameFromTheGame()
        {
            FakeGame.Start();
            FakeGame.Texts("Achievement_New_Name", "Brand New", "Achievement_New_Desc", "Do something new.");
            FakeGame.Achievements(new Achievement { ID = "ACHIEVEMENT_NEW", Name = "Achievement_New_Name", Description = "Achievement_New_Desc" });
            Assert.Equal("Achievement unlocked: Brand New. Do something new.", Achievements.Unlocked("ACHIEVEMENT_NEW"));
            Assert.Equal("Achievement progress: Brand New, 1 of 4.", Achievements.Progress("achievement_new", 1, 4));
        }

        [Fact]
        public void AnUnknownAchievementIsNamedFromItsId()
        {
            FakeGame.Start();
            FakeGame.Achievements(new Achievement { ID = "ACHIEVEMENT_OTHER", Name = "x", Description = "y" });
            Assert.Equal("Achievement unlocked: Kills ghost.", Achievements.Unlocked("ACHIEVEMENT_KILLS_GHOST"));
            // Before the game has read its list there is no list at all.
            FakeGame.Clear();
            Achievements.Title("ACHIEVEMENT_KILLS_GHOST", out string name, out string desc);
            Assert.Equal("Kills ghost", name);
            Assert.Null(desc);
        }

        [Fact]
        public void TheModsOwnNameComesFirst()
        {
            FakeGame.Start();
            FakeGame.Achievements(new Achievement { ID = "ACHIEVEMENT_WIN_HARD", Name = "Achievement_Hard", Description = "Achievement_Hard_Desc" });
            Achievements.Title("ACHIEVEMENT_WIN_HARD", out string name, out string desc);
            Assert.Equal("Hard", name);
            Assert.Equal("Beat the game on Hard setting.", desc);
        }

        [Fact]
        public void WithoutSteamTheSteamListIsEmpty()
        {
            Assert.Empty(Achievements.SteamList());
            Assert.Equal("Zombie Zapper. locked. Kill 200 Zombies in combat.", Achievements.Describe("ACHIEVEMENT_KILLS_ZOMBIE", false));
            Assert.Equal("Fisto. unlocked. Punch Darkness... Right in the face.", Achievements.Describe("ACHIEVEMENT_FISTO", true));
        }
    }
}
