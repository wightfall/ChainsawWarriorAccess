using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CWAccess.Game;
using CWAccess.Nav;
using UnityEngine;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The developer's command file (CWAccess\commands.txt): every command and its syntax that the test scripts use keeps
    /// working, and a line that cannot be run says why in the log as a warning instead of failing silently or with an
    /// error. Commands that need Unity or Steam to run are checked here only as far as their arguments.
    /// </summary>
    public class DebugCommandTests : ModTest
    {
        /// <summary>A screen of plain buttons.</summary>
        private sealed class Menu : ScreenContext
        {
            public override string Id => "test:menu";

            public override string Title()
            {
                return "Menu";
            }

            public override List<NavItem> Build()
            {
                return new List<NavItem> { NavItem.Button("one", () => "One", () => { }), NavItem.Button("two", () => "Two", () => { }) };
            }
        }

        private readonly string dir = TestPaths.NewTempDir();

        public DebugCommandTests()
        {
            Log.ResetForTests();
            Perf.ResetForTests();
            DebugCommands.ResetForTests();
            Log.Init(dir);
        }

        public override void Dispose()
        {
            base.Dispose();
            DebugCommands.ResetForTests();
            Perf.ResetForTests();
            Log.ResetForTests();
            Entry.ModDir = null;
            Directory.Delete(dir, true);
        }

        /// <summary>The log's lines without their times.</summary>
        private List<string> LogLines => LogTests.ReadLines(Log.Path).Select(l => l.Substring(13)).ToList();

        private static DebugCommand Parsed(string line)
        {
            DebugCommand c = DebugCommands.Parse(line, out string error);
            Assert.True(c != null, line + ": " + error);
            Assert.Null(error);
            return c;
        }

        private static string Refused(string line)
        {
            DebugCommand c = DebugCommands.Parse(line, out string error);
            Assert.Null(c);
            Assert.False(string.IsNullOrEmpty(error));
            return error;
        }

        /// <summary>The README's examples and the lines the test scripts send.</summary>
        [Theory]
        [InlineData("key DownArrow")]
        [InlineData("key E shift")]
        [InlineData("key Alpha1")]
        [InlineData("key Return")]
        [InlineData("say Hello")]
        [InlineData("state")]
        [InlineData("dump")]
        [InlineData("dumpgo HelpGuide_Contents")]
        [InlineData("dumptexts")]
        [InlineData("dumplabels")]
        [InlineData("dumpcards")]
        [InlineData("gametemplate")]
        [InlineData("card Agent09")]
        [InlineData("give Laser")]
        [InlineData("stat mnWounds 3")]
        [InlineData("stat mnWoundsMax 40")]
        [InlineData("stat mnCurrentTime 25")]
        [InlineData("skill ST_Climbing")]
        [InlineData("gamestate GS_ResponceLucky")]
        [InlineData("screen SteamError")]
        [InlineData("endscreen lose_venom")]
        [InlineData("endscreen")]
        [InlineData("speech host")]
        [InlineData("speech auto")]
        [InlineData("shot comic/s1_001")]
        [InlineData("shot")]
        [InlineData("perf 10")]
        [InlineData("perf")]
        [InlineData("achievements")]
        [InlineData("keybindings")]
        [InlineData("steamachievements")]
        [InlineData("achievementsay ACHIEVEMENT_WIN_HARD")]
        [InlineData("achievementprogress ACHIEVEMENT_KILLS_TOTAL")]
        [InlineData("clearachievement ACHIEVEMENT_FISTO")]
        [InlineData("stats")]
        [InlineData("setstat stat_ending_lose_wounds 0")]
        [InlineData("sandbox on")]
        [InlineData("sandbox off")]
        [InlineData("sandbox")]
        [InlineData("backupsaves")]
        [InlineData("deletesave 3")]
        [InlineData("restoresaves")]
        [InlineData("bestscore easy 0")]
        [InlineData("help")]
        public void EveryCommandTheScriptsUseIsUnderstood(string line)
        {
            Assert.Equal(line.Split(' ')[0], Parsed(line).Name);
        }

        /// <summary>
        /// restoresaves takes the newest backup: every backupsaves makes a folder named by the time, so a backup made
        /// after a slot was deleted never replaces an older one. Other folders are not backups.
        /// </summary>
        [Fact]
        public void RestoringSavesTakesTheNewestBackup()
        {
            string root = TestPaths.NewTempDir();
            try
            {
                Assert.Null(DebugCommands.NewestSaveBackup(Path.Combine(root, "none")));
                Assert.Null(DebugCommands.NewestSaveBackup(root));
                foreach (string name in new[] { "20261211-093000", "20261211-213000", "20261209-235959", "notes", "2026121a-213001", "20261211213001" })
                {
                    Directory.CreateDirectory(Path.Combine(root, name));
                }
                File.WriteAllText(Path.Combine(root, "20261212-000000"), "a file, not a backup");
                Assert.Equal(Path.Combine(root, "20261211-213000"), DebugCommands.NewestSaveBackup(root));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        /// <summary>
        /// restoresaves deletes a save from Steam Cloud only when its backup says the save was not there: a backup
        /// without complete.txt (made before 0.3.9, or stopped halfway) deletes nothing.
        /// </summary>
        [Fact]
        public void RestoringSavesDeletesOnlyWhatTheBackupSaysWasMissing()
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                Assert.False(DebugCommands.BackupSaysAbsent(dir, "save2.dat"));
                DebugCommands.WriteBackupComplete(dir, new[] { "save2.dat", "save3.dat" });
                Assert.True(DebugCommands.BackupSaysAbsent(dir, "save2.dat"));
                Assert.True(DebugCommands.BackupSaysAbsent(dir, "SAVE3.DAT"));
                Assert.False(DebugCommands.BackupSaysAbsent(dir, "save1.dat"));
                Assert.False(DebugCommands.BackupSaysAbsent(dir, "meta.dat"));
                DebugCommands.WriteBackupComplete(dir, new string[0]);
                Assert.False(DebugCommands.BackupSaysAbsent(dir, "save2.dat"));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void EveryCommandInTheListIsUnderstood()
        {
            foreach (string usage in DebugCommands.Usage)
            {
                string name = usage.Split(' ')[0];
                DebugCommands.Parse(name, out string error);
                Assert.DoesNotContain("Unknown command", error ?? string.Empty);
            }
        }

        [Fact]
        public void KeysAndTheirModifiersAreReadInAnyCaseAndOrder()
        {
            DebugCommand c = Parsed("key downarrow");
            Assert.Equal(KeyCode.DownArrow, c.Value);
            Assert.False(c.Shift || c.Ctrl);
            c = Parsed("  KEY   F1   Ctrl   SHIFT  ");
            Assert.Equal(KeyCode.F1, c.Value);
            Assert.True(c.Shift && c.Ctrl);
            Assert.Equal("key", c.Name);
        }

        [Fact]
        public void AnUnknownKeyOrModifierIsRefused()
        {
            Assert.Contains("no key Nonsense", Refused("key Nonsense"));
            Assert.Contains("alt", Refused("key E alt"));
            Assert.Contains("key KeyName", Refused("key"));
            // Numbers are not key names (1 is Alpha1 or Keypad1).
            Assert.Contains("no key 1", Refused("key 1"));
        }

        [Fact]
        public void StatSetsAFieldOfThePlayerWithAValueOfItsType()
        {
            DebugCommand c = Parsed("stat mnWounds 3");
            Assert.Equal("mnWounds", c.Field.Name);
            Assert.Equal(3, c.Value);
            Assert.Equal("mnPoison", Parsed("stat mnpoison 0").Field.Name);
            Assert.Equal(ESkillType.ST_Hiding, Parsed("stat meSkill st_hiding").Value);
            Assert.Equal(true, Parsed("stat mbRevealed true").Value);
            Assert.Equal(-2, Parsed("stat mnRadiation -2").Value);
        }

        [Fact]
        public void StatRefusesUnknownFieldsAndValuesThatDoNotFit()
        {
            Assert.Contains("no field nosuchfield", Refused("stat nosuchfield 3"));
            Assert.Contains("lots is not a value for mnWounds (Int32)", Refused("stat mnWounds lots"));
            Assert.Contains("3.5 is not a value for mnWounds", Refused("stat mnWounds 3.5"));
            Assert.Contains("is not a value for mnWounds", Refused("stat mnWounds 99999999999"));
            Assert.Contains("maybe is not a value for mbRevealed (Boolean)", Refused("stat mbRevealed maybe"));
            Assert.Contains("no meSkill ST_Flying", Refused("stat meSkill ST_Flying"));
            Assert.Contains("cannot be set from text", Refused("stat mpEquipment Laser"));
            Assert.Contains("stat FieldName value", Refused("stat mnWounds"));
            Assert.Contains("stat FieldName value", Refused("stat mnWounds 3 4"));
        }

        [Fact]
        public void GameStatesSkillsAndEndingsAreNamesInAnyCase()
        {
            Assert.Equal(EGameState.GS_ResponceLucky, Parsed("gamestate gs_responcelucky").Value);
            Assert.Equal(ESkillType.ST_Climbing, Parsed("skill ST_CLIMBING").Value);
            Assert.Equal(EEndGameType.lose_venom, Parsed("endscreen LOSE_VENOM").Value);
            Assert.Equal(EEndGameType.lose_time, Parsed("endscreen").Value);
        }

        [Fact]
        public void UnknownGameStatesSkillsAndEndingsAreRefusedWithTheNamesThereAre()
        {
            string error = Refused("gamestate Nonsense");
            Assert.StartsWith("gamestate: no game state Nonsense (", error);
            Assert.Contains("GS_PreAction", error);
            Assert.Contains("ST_Climbing", Refused("skill Flying"));
            Assert.Contains("lose_venom", Refused("endscreen lose_badly"));
            // Numbers would pick any value, named or not.
            Refused("gamestate 9");
            Refused("skill 99");
            Assert.Contains("gamestate GS_Name", Refused("gamestate"));
            Assert.Contains("skill ST_Name", Refused("skill ST_Climbing ST_Hiding"));
        }

        [Fact]
        public void PerfTakesSecondsAboveZero()
        {
            Assert.Equal(10f, Parsed("perf").Value);
            Assert.Equal(2.5f, Parsed("perf 2.5").Value);
            foreach (string bad in new[] { "perf 0", "perf -1", "perf NaN", "perf lots", "perf 1 2", "perf Infinity", "perf 2,5" })
            {
                Assert.Contains("not a number of seconds above 0", Refused(bad));
            }
        }

        [Fact]
        public void TextCommandsKeepTheirWholeText()
        {
            Assert.Equal("Hello   there, soldier", Parsed("say  Hello   there, soldier ").Text);
            Assert.Equal("Agent09", Parsed("card Agent09").Text);
            Assert.Equal("Laser Lance", Parsed("give Laser Lance").Text);
            Assert.Equal("comic/s1_001", Parsed("shot comic/s1_001").Value);
            Assert.Equal("shot", Parsed("shot").Value);
            foreach (string bare in new[] { "say", "card", "give", "dumpgo", "screen" })
            {
                Assert.Contains(bare + ": use " + bare + " ", Refused(bare));
            }
        }

        [Fact]
        public void OptionalArgumentsHaveTheirDefaults()
        {
            Assert.Equal("auto", Parsed("speech").Value);
            Assert.Equal("host", Parsed("speech HOST").Value);
            Assert.Equal("ACHIEVEMENT_WIN_HARD", Parsed("achievementsay").Value);
            Assert.Equal("ACHIEVEMENT_KILLS_TOTAL", Parsed("achievementprogress").Value);
            Assert.Equal(1, Parsed("achievementprogress").Progress);
            Assert.Equal(2, Parsed("deletesave 2").Value);
            Assert.Contains("deletesave 1-3", Refused("deletesave"));
            Assert.Contains("deletesave 1-3", Refused("deletesave 4"));
            Assert.Contains("deletesave 1-3", Refused("deletesave all"));
            Assert.Contains("takes nothing after it", Refused("restoresaves now"));
            Assert.Equal(42, Parsed("achievementprogress ACHIEVEMENT_KILLS_TOTAL 42").Progress);
            Assert.Contains("achievementprogress [AchievementId] [1-99]", Refused("achievementprogress ACHIEVEMENT_KILLS_TOTAL 100"));
            Assert.Contains("achievementprogress [AchievementId] [1-99]", Refused("achievementprogress ACHIEVEMENT_KILLS_TOTAL x"));
            Assert.Contains("speech [host|auto]", Refused("speech loud"));
            Assert.Contains("achievementsay [AchievementId]", Refused("achievementsay A B"));
        }

        [Fact]
        public void CommandsWithoutArgumentsRefuseWordsAfterThem()
        {
            Assert.Equal("state: takes nothing after it (now please)", Refused("state now please"));
            Refused("dump everything");
            Refused("help me");
        }

        [Fact]
        public void UnknownCommandsAndEmptyLinesAreRefused()
        {
            Assert.Equal("Unknown command: frobnicate (\"help\" lists the commands)", Refused("frobnicate 3"));
            Assert.Equal("No command", Refused("   "));
            Assert.Equal("No command", Refused(null));
            Assert.Equal("say", Parsed("SAY hi").Name);
        }

        /// <summary>The in-game check: the warning comes right after the line it is about, and later lines still run.</summary>
        [Fact]
        public void BadLinesAreLoggedAsWarningsAndTheNextLinesStillRun()
        {
            foreach (string line in new[] { "stat nosuchfield 3", "gamestate Nonsense", "perf soon", "frobnicate", "say still running" }) DebugCommands.Execute(line);
            List<string> log = LogLines;
            Assert.Equal("[Info] [cmd] stat nosuchfield 3", log[0]);
            Assert.StartsWith("[Warn] stat: the player has no field nosuchfield", log[1]);
            Assert.Equal("[Info] [cmd] gamestate Nonsense", log[2]);
            Assert.StartsWith("[Warn] gamestate: no game state Nonsense", log[3]);
            Assert.Equal("[Warn] perf: soon is not a number of seconds above 0", log[5]);
            Assert.Equal("[Warn] Unknown command: frobnicate (\"help\" lists the commands)", log[7]);
            Assert.Equal("[say] still running", log[9]);
            Assert.DoesNotContain(log, l => l.StartsWith("[Error]"));
            Assert.Equal("still running", LastSpoken);
        }

        /// <summary>The scripts read the line after "[cmd] state" as the state of the game.</summary>
        [Fact]
        public void StateWritesTheScreenTheContextAndTheGameRightAfterTheCommand()
        {
            DebugCommands.Execute("state");
            FakeGame.Start();
            FakeGame.Screen(Unity, "Game");
            FakeGame.Hud(Unity, EActionType.AT_Escape, EActionType.AT_Melee);
            G.Game.meGameState = EGameState.GS_PreAction;
            DebugCommands.Execute("state");
            Navigator.SetContext(new Menu(), announce: false);
            DebugCommands.Execute("state");
            Assert.Equal(new[]
            {
                "[Info] [cmd] state",
                "[Info] Screen  context none",
                "[Info] [cmd] state",
                "[Info] Screen Game context none game state GS_PreAction actions AT_Escape,AT_Melee,AT_None,AT_None",
                "[Info] [cmd] state",
                "[Info] Screen Game context test:menu game state GS_PreAction actions AT_Escape,AT_Melee,AT_None,AT_None",
            }, LogLines);
        }

        [Fact]
        public void StatChangesThePlayerOfTheGameInProgress()
        {
            DebugCommands.Execute("stat mnWounds 3");
            Assert.Equal("[Warn] stat: no game in progress", LogLines.Last());
            CGame game = FakeGame.Start();
            DebugCommands.Execute("stat mnWounds 3");
            DebugCommands.Execute("stat meSkill ST_Hiding");
            Assert.Equal(3, game.mpPlayer.mnWounds);
            Assert.Equal(ESkillType.ST_Hiding, game.mpPlayer.meSkill);
            Assert.Contains("[Info] Set mnWounds = 3", LogLines);
            Assert.Contains("[Info] Set meSkill = ST_Hiding", LogLines);
        }

        [Fact]
        public void CommandsThatNeedAGameSayWhenThereIsNone()
        {
            foreach (string line in new[] { "skill ST_Climbing", "gamestate GS_PreAction", "give Laser", "card Agent09" }) DebugCommands.Execute(line);
            List<string> warnings = LogLines.Where(l => l.StartsWith("[Warn]")).ToList();
            Assert.Equal(new[]
            {
                "[Warn] skill: no game in progress",
                "[Warn] gamestate: no game in progress",
                "[Warn] give: no game in progress",
                "[Warn] card: only while a card lies face down",
            }, warnings);
        }

        [Fact]
        public void AnUnknownScreenIsRefusedWithTheScreensOfTheScene()
        {
            FakeGame.Start();
            FakeGame.Screen(Unity, "MainMenu");
            FakeGame.Screen(Unity, "Options");
            DebugCommands.Execute("screen Nonsense");
            Assert.Equal("[Warn] screen: no screen Nonsense in this scene (MainMenu, Options)", LogLines.Last());
        }

        [Fact]
        public void KeySayPerfAndHelpRun()
        {
            Navigator.SetContext(new Menu(), announce: false);
            DebugCommands.Execute("key DownArrow");
            Assert.Equal("two", Navigator.Focused.Key);
            DebugCommands.Execute("say Ready");
            Assert.Equal("Ready", LastSpoken);
            DebugCommands.Execute("achievementsay ACHIEVEMENT_WIN_HARD");
            Assert.Equal(Loc.Get("achievement_unlocked", Loc.Get("achname_ACHIEVEMENT_WIN_HARD"), Loc.Get("achdesc_ACHIEVEMENT_WIN_HARD")), LastSpoken);
            DebugCommands.Execute("perf 2");
            Assert.True(Perf.Measuring);
            DebugCommands.Execute("help");
            Assert.Equal(DebugCommands.Usage.Length, LogLines.Count(l => l.StartsWith("[Info] command: ")));
            Assert.DoesNotContain(LogLines, l => l.StartsWith("[Warn]") || l.StartsWith("[Error]"));
        }

        /// <summary>The command file is read five times a second, run line by line in order, and removed.</summary>
        [Fact]
        public void TheCommandFileIsReadInOrderAndRemoved()
        {
            Entry.ModDir = dir;
            string file = Path.Combine(dir, "commands.txt");
            File.WriteAllText(file, "say one\n\n  say two  \nfrobnicate\n");
            DebugCommands.Tick();
            Assert.True(File.Exists(file), "read only with CommandFile on");

            Settings.CommandFile.Value = true;
            DebugCommands.Tick();
            Assert.Equal(new[] { "one", "two" }, TakeSpeech());
            Assert.False(File.Exists(file));
            Assert.Empty(Directory.GetFiles(dir, "commands*"));
            Assert.Contains("[Warn] Unknown command: frobnicate (\"help\" lists the commands)", LogLines);

            // Lines written later are read at the next look, not before 0.2 seconds have passed.
            File.WriteAllText(file, "say three\n");
            Wait(0.1f);
            DebugCommands.Tick();
            Assert.Empty(Spoken);
            Wait(0.15f);
            DebugCommands.Tick();
            Assert.Equal("three", LastSpoken);
        }

        /// <summary>A file left behind by a read that failed is read before a new command file.</summary>
        [Fact]
        public void AFileLeftByAFailedReadIsReadFirst()
        {
            Entry.ModDir = dir;
            Settings.CommandFile.Value = true;
            File.WriteAllText(Path.Combine(dir, "commands.txt.reading"), "say left over\n");
            File.WriteAllText(Path.Combine(dir, "commands.txt"), "say new\n");
            DebugCommands.Tick();
            Assert.Equal("left over", LastSpoken);
            Wait(0.25f);
            DebugCommands.Tick();
            Assert.Equal("new", LastSpoken);
        }

        /// <summary>A command file made read-only is still read once and removed, not read again at every look.</summary>
        [Fact]
        public void AReadOnlyCommandFileIsReadOnce()
        {
            Entry.ModDir = dir;
            Settings.CommandFile.Value = true;
            string file = Path.Combine(dir, "commands.txt");
            File.WriteAllText(file, "say once\n");
            File.SetAttributes(file, FileAttributes.ReadOnly);
            DebugCommands.Tick();
            Wait(0.25f);
            DebugCommands.Tick();
            Assert.Equal(new[] { "once" }, Spoken);
            Assert.Empty(Directory.GetFiles(dir, "commands*"));
        }

        /// <summary>A command file another program keeps open is waited for; when that lasts, the log says so once.</summary>
        [Fact]
        public void ACommandFileThatStaysLockedIsReportedOnceAndReadWhenFree()
        {
            Entry.ModDir = dir;
            Settings.CommandFile.Value = true;
            string file = Path.Combine(dir, "commands.txt");
            File.WriteAllText(file, "say free\n");
            using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                for (int i = 0; i < 15; i++)
                {
                    DebugCommands.Tick();
                    Wait(0.25f);
                }
            }
            Assert.Single(LogLines, l => l.StartsWith("[Warn] Cannot read the command file"));
            Assert.Empty(Spoken);
            DebugCommands.Tick();
            Assert.Equal("free", LastSpoken);
        }

        /// <summary>Every command is documented in the README, where developers look for them.</summary>
        [Fact]
        public void EveryCommandIsInTheReadme()
        {
            string readme = File.ReadAllText(Path.Combine(TestPaths.Root, "README.md"));
            int start = readme.IndexOf("## Building from source", StringComparison.Ordinal);
            Assert.True(start >= 0, "README has no Building from source section");
            int end = readme.IndexOf("\n## ", start + 1, StringComparison.Ordinal);
            string section = end < 0 ? readme.Substring(start) : readme.Substring(start, end - start);
            var missing = DebugCommands.Usage.Select(u => u.Split(' ')[0]).Where(n => !section.Contains("`" + n + " ") && !section.Contains("`" + n + "`")).ToList();
            Assert.True(missing.Count == 0, "Debug commands missing from the README: " + string.Join(", ", missing));
        }
    }
}
