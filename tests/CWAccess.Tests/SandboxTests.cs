using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CWAccess.Patches;
using HarmonyLib;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// Testing on a player's computer must not change the player's Steam records: with "sandbox on" the game's own writes
    /// to Steam (achievements, statistics, leaderboard scores, saves and best scores in Steam Cloud) are kept back and
    /// logged. The game's code is read here to prove that no other way to Steam is left open. The debug commands that
    /// undo what a test did (bestscore, clearachievement) and the statistics list are checked as far as they run without
    /// Steam.
    /// </summary>
    public class SandboxTests : ModTest
    {
        private readonly string dir = TestPaths.NewTempDir();

        public SandboxTests()
        {
            Log.ResetForTests();
            Log.Init(dir);
        }

        public override void Dispose()
        {
            base.Dispose();
            Log.ResetForTests();
            Directory.Delete(dir, true);
        }

        /// <summary>The log's lines without their times.</summary>
        private List<string> LogLines => LogTests.ReadLines(Log.Path).Select(l => l.Substring(13)).ToList();

        [Fact]
        public void TheGameWritesToSteamAsUsualUntilTheSandboxIsOn()
        {
            Assert.False(TestSandbox.On);
            Assert.True(TestSandbox.Lets("CSavesSteam.SaveData(save3.dat, ...)"));
            Assert.Equal(0, TestSandbox.Kept);
            Assert.DoesNotContain(LogLines, l => l.Contains("sandbox"));
        }

        [Fact]
        public void WithTheSandboxOnEachWriteIsKeptBackAndLogged()
        {
            SandboxPatch.IsPatched = m => true;
            DebugCommands.Execute("sandbox on");
            Assert.True(TestSandbox.On);
            Assert.Contains("[Info] sandbox: on; the game's achievements, statistics, leaderboard scores and saves are kept from Steam (kept so far: 0)", LogLines);

            Assert.False(TestSandbox.Lets("StatsAndAchievementsSteam.SetAchievement(ACHIEVEMENT_FISTO)"));
            Assert.False(TestSandbox.Lets("CSavesSteam.SaveData(meta.dat, LatestSave:0)"));
            Assert.Equal(2, TestSandbox.Kept);
            Assert.Contains("[Info] sandbox: kept from Steam: StatsAndAchievementsSteam.SetAchievement(ACHIEVEMENT_FISTO)", LogLines);

            DebugCommands.Execute("sandbox");
            Assert.Contains("[Info] sandbox: on; the game's achievements, statistics, leaderboard scores and saves are kept from Steam (kept so far: 2)", LogLines);
            DebugCommands.Execute("sandbox off");
            Assert.False(TestSandbox.On);
            Assert.True(TestSandbox.Lets("CSavesSteam.SaveData(meta.dat, LatestSave:0)"));
            Assert.Contains("[Info] sandbox: off; the game writes to Steam as usual (kept while it was on: 2)", LogLines);

            // On again: the count starts from nothing.
            DebugCommands.Execute("sandbox on");
            Assert.Equal(0, TestSandbox.Kept);
        }

        [Fact]
        public void ACommandThatWritesOnPurposeIsLetThroughWithTheSandboxOn()
        {
            TestSandbox.On = true;
            using (TestSandbox.Allow())
            {
                Assert.True(TestSandbox.Lets("CSavesSteam.DeleteData(save3.dat)"));
                using (TestSandbox.Allow()) Assert.True(TestSandbox.Lets("CSavesSteam.SaveData(meta.dat, ...)"));
                Assert.True(TestSandbox.Lets("CSavesSteam.SaveData(meta.dat, ...)"));
            }
            Assert.False(TestSandbox.Lets("CSavesSteam.SaveData(meta.dat, ...)"));
            IDisposable twice = TestSandbox.Allow();
            twice.Dispose();
            twice.Dispose();
            Assert.True(TestSandbox.Holds);
            Assert.Equal(1, TestSandbox.Kept);
        }

        /// <summary>
        /// It is not turned on while the game could still write: outside the game Harmony has patched nothing, and a
        /// writer the patch is missing from is named.
        /// </summary>
        [Fact]
        public void TheSandboxIsNotTurnedOnWhileTheGameCouldStillWriteToSteam()
        {
            DebugCommands.Execute("sandbox on");
            Assert.False(TestSandbox.On);
            Assert.Contains(LogLines, l => l.StartsWith("[Warn] sandbox: not turned on", StringComparison.Ordinal));

            SandboxPatch.IsPatched = m => m.Name != "SaveData";
            DebugCommands.Execute("sandbox on");
            Assert.False(TestSandbox.On);
            Assert.Contains("[Warn] sandbox: not turned on; the game could still write to Steam through CSavesSteam.SaveData", LogLines);
            Assert.DoesNotContain(LogLines, l => l.StartsWith("[Error]", StringComparison.Ordinal));
        }

        /// <summary>
        /// Every call in the game that writes to Steam - achievements, statistics, leaderboards, Steam Cloud files - is
        /// inside a method the sandbox keeps back. The leaderboard upload runs in a coroutine that only AddScore starts.
        /// </summary>
        [Fact]
        public void TheSandboxCoversEveryWayTheGameWritesToSteam()
        {
            var writes = new HashSet<string>();
            foreach (MethodDefinition method in GameMethods())
            {
                foreach (Instruction ins in method.Body.Instructions)
                {
                    var called = ins.Operand as MethodReference;
                    if (called != null && (ins.OpCode == OpCodes.Call || ins.OpCode == OpCodes.Callvirt) && IsSteamWrite(called))
                    {
                        writes.Add(Outer(method.DeclaringType).Name + "." + (method.DeclaringType.IsNested ? method.DeclaringType.Name : method.Name));
                    }
                }
            }
            var covered = new HashSet<string>(SandboxPatch.Writers.Select(w => w.Key.Name + "." + w.Value));
            List<string> open = writes.Where(w => !covered.Contains(w) && !(w.StartsWith("CScoresSteam.", StringComparison.Ordinal) && w.Contains("UploadScore"))).ToList();
            Assert.True(open.Count == 0, "Steam writes the sandbox does not keep back: " + string.Join(", ", open));
            Assert.Contains(writes, w => w.StartsWith("CScoresSteam.", StringComparison.Ordinal) && w.Contains("UploadScore"));
            Assert.Contains("CSavesSteam.SaveData", writes);
            Assert.Contains("StatsAndAchievementsSteam.IncrementAchievementStat", writes);

            // AddScore is the only way to the upload; each writer is a method of the game.
            Assert.Equal(new[] { "CScoresSteam.AddScore" }, CallersOf("UploadScore"));
            foreach (KeyValuePair<Type, string> w in SandboxPatch.Writers) Assert.NotNull(SandboxPatch.Find(w));
        }

        [Fact]
        public void TheSandboxRunsAfterTheModsOwnPrefixesOnTheSameMethods()
        {
            MethodInfo prefix = typeof(SandboxPatch).GetMethod("Prefix", BindingFlags.NonPublic | BindingFlags.Static);
            var priority = (HarmonyPriority)prefix.GetCustomAttributes(typeof(HarmonyPriority), false).Single();
            Assert.Equal(Priority.Last, priority.info.priority);
        }

        [Fact]
        public void WhatIsKeptBackIsLoggedWithItsArguments()
        {
            MethodBase save = typeof(CSavesSteam).GetMethod("SaveData");
            Assert.Equal("CSavesSteam.SaveData(meta.dat, LatestSave:0,EasyScore:130,MedScore:990,HardScore:0,)",
                SandboxPatch.Describe(save, new object[] { "meta.dat", "LatestSave:0,EasyScore:130,MedScore:990,HardScore:0," }));
            string longSave = SandboxPatch.Describe(save, new object[] { "save3.dat", new string('x', 200) });
            Assert.Equal("CSavesSteam.SaveData(save3.dat, " + new string('x', 57) + "...)", longSave);
            Assert.Equal("CScoresSteam.AddScore(Chainsaw Warrior Score - Easy: 130)",
                SandboxPatch.Describe(typeof(CScoresSteam).GetMethod("AddScore"), new object[] { new IScores.Score(string.Empty, 130, "Chainsaw Warrior Score - Easy") }));
            Assert.Equal("StatsAndAchievementsSteam.StoreStats()", SandboxPatch.Describe(typeof(AurochDigital.StatsAndAchievementsSteam).GetMethod("StoreStats"), new object[0]));
            Assert.Equal("CGameManager.SaveGame(3)", SandboxPatch.Describe(typeof(CGameManager).GetMethod("SaveGame"), new object[] { 3 }));
            Assert.Equal("CSavesSteam.DeleteData(null)", SandboxPatch.Describe(typeof(CSavesSteam).GetMethod("DeleteData"), new object[] { null }));
        }

        /// <summary>A save the sandbox kept back is not announced as saved; without the sandbox it is.</summary>
        [Fact]
        public void ASaveTheSandboxKeptBackIsNotSaidToBeSaved()
        {
            MethodInfo postfix = typeof(SaveGamePatch).GetMethod("Postfix", BindingFlags.NonPublic | BindingFlags.Static);
            TestSandbox.On = true;
            postfix.Invoke(null, new object[] { 3, true });
            Assert.Empty(Spoken);
            TestSandbox.On = false;
            postfix.Invoke(null, new object[] { 3, true });
            Assert.Equal(new[] { "Game saved in slot 3, in place of the old save." }, Spoken);
        }

        [Fact]
        public void TheNewCommandsAndTheirArgumentsAreUnderstood()
        {
            Assert.True((bool)Parsed("sandbox on").Value);
            Assert.False((bool)Parsed("SANDBOX Off").Value);
            Assert.Null(Parsed("sandbox").Value);
            Assert.Equal("stats", Parsed("stats").Name);
            Assert.Equal("ACHIEVEMENT_FISTO", Parsed("clearachievement ACHIEVEMENT_FISTO").Value);
            DebugCommand c = Parsed("bestscore Easy 0");
            Assert.Equal("EasyScore", c.Value);
            Assert.Equal(0, c.Number);
            c = Parsed("bestscore hard 990");
            Assert.Equal("HardScore", c.Value);
            Assert.Equal(990, c.Number);
            Assert.Equal("MedScore", Parsed("bestscore MEDIUM 5").Value);
            c = Parsed("setstat stat_ending_lose_wounds 0");
            Assert.Equal("stat_ending_lose_wounds", c.Value);
            Assert.Equal(0, c.Number);
            Assert.Equal(2, Parsed("setstat STAT_ENDINGS_SEEN 2").Number);

            foreach (string bad in new[] { "sandbox maybe", "sandbox on off", "stats now", "clearachievement", "clearachievement A B", "bestscore", "bestscore easy", "bestscore classic 5", "bestscore easy -1", "bestscore easy lots", "bestscore easy 5 6", "setstat", "setstat stat_kills_rat", "setstat stat_kills_rat -1", "setstat stat_kills_rat many", "setstat stat_kills_rat 1 2" })
            {
                Assert.True(DebugCommands.Parse(bad, out string error) == null, bad);
                Assert.False(string.IsNullOrEmpty(error), bad);
            }
        }

        /// <summary>The keys bestscore changes are the ones the game writes its best scores under.</summary>
        [Fact]
        public void BestScoresAreTheGamesOwnKeysInTheMetaFile()
        {
            MethodDefinition saveMeta = GameMethods().Single(m => m.DeclaringType.Name == "CGameManager" && m.Name == "SaveMetaData");
            var keys = saveMeta.Body.Instructions.Where(i => i.OpCode == OpCodes.Ldstr).Select(i => (string)i.Operand).ToList();
            foreach (string difficulty in new[] { "easy", "medium", "hard" }) Assert.Contains(DebugCommands.BestScoreKey(difficulty), keys);
            Assert.Null(DebugCommands.BestScoreKey("classic"));
        }

        /// <summary>The statistics listed are every one the game writes (each ending from its kinds of ending).</summary>
        [Fact]
        public void TheStatisticsListedAreEveryOneTheGameWrites()
        {
            List<string> names = DebugCommands.StatNames(null);
            Assert.Equal(names.Count, names.Distinct().Count());
            foreach (string ending in Enum.GetNames(typeof(EEndGameType))) Assert.Contains("stat_ending_" + ending, names);
            var literals = GameMethods().SelectMany(m => m.Body.Instructions)
                .Where(i => i.OpCode == OpCodes.Ldstr && ((string)i.Operand).StartsWith("stat_", StringComparison.Ordinal))
                .Select(i => (string)i.Operand).Distinct().ToList();
            Assert.NotEmpty(literals);
            foreach (string s in literals) Assert.True(s == "stat_ending_" || names.Contains(s), s + " is not listed");

            FakeGame.Achievements(
                new Achievement { ID = "A", Requirements = new[] { new Requirement { IsStat = true, Tag = "stat_kills_rat", Value = 100 } } },
                new Achievement { ID = "B", Requirements = new[] { new Requirement { IsStat = true, Tag = "stat_new", Value = 5 }, new Requirement { IsStat = false, Tag = "not_a_stat" } } },
                new Achievement { ID = "C" });
            names = DebugCommands.StatNames(CStatsManager.Achievements);
            Assert.Single(names, "stat_kills_rat");
            Assert.Contains("stat_new", names);
            Assert.DoesNotContain("not_a_stat", names);
        }

        /// <summary>setstat takes a statistic of the game by its name in any case, and no other.</summary>
        [Fact]
        public void AStatisticIsFoundByItsNameInAnyCase()
        {
            Assert.Equal("stat_ending_lose_slime", DebugCommands.StatName(null, "Stat_Ending_Lose_Slime"));
            Assert.Equal("stat_endings_seen", DebugCommands.StatName(null, "stat_endings_seen"));
            Assert.Null(DebugCommands.StatName(null, "stat_ending_"));
            Assert.Null(DebugCommands.StatName(null, "kills"));
            FakeGame.Achievements(new Achievement { ID = "B", Requirements = new[] { new Requirement { IsStat = true, Tag = "stat_new", Value = 5 } } });
            Assert.Equal("stat_new", DebugCommands.StatName(CStatsManager.Achievements, "STAT_NEW"));
        }

        [Fact]
        public void AnAchievementIsFoundByItsIdInAnyCase()
        {
            var list = new List<Achievement> { new Achievement { ID = "ACHIEVEMENT_WIN_EASY" }, new Achievement { ID = "ACHIEVEMENT_FISTO" } };
            Assert.Equal("ACHIEVEMENT_FISTO", DebugCommands.AchievementId(list, "achievement_fisto"));
            Assert.Null(DebugCommands.AchievementId(list, "ACHIEVEMENT_FIST"));
            Assert.Null(DebugCommands.AchievementId(null, "ACHIEVEMENT_FISTO"));
        }

        private static DebugCommand Parsed(string line)
        {
            DebugCommand c = DebugCommands.Parse(line, out string error);
            Assert.True(c != null, line + ": " + error);
            return c;
        }

        /// <summary>Calls that change what Steam keeps for the player.</summary>
        private static bool IsSteamWrite(MethodReference m)
        {
            string type = m.DeclaringType.FullName;
            if (type == "Steamworks.SteamUserStats")
            {
                return new[] { "SetAchievement", "ClearAchievement", "SetStat", "UpdateAvgRateStat", "StoreStats", "ResetAllStats", "IndicateAchievementProgress", "UploadLeaderboardScore", "FindOrCreateLeaderboard", "AttachLeaderboardUGC" }.Contains(m.Name);
            }
            if (type == "Steamworks.SteamRemoteStorage")
            {
                return m.Name.StartsWith("FileWrite", StringComparison.Ordinal) || new[] { "FileDelete", "FileForget", "FileShare", "SetSyncPlatforms", "CommitPublishedFileUpdate" }.Contains(m.Name);
            }
            return false;
        }

        private static TypeDefinition Outer(TypeDefinition t)
        {
            while (t.DeclaringType != null) t = t.DeclaringType;
            return t;
        }

        /// <summary>The methods of the game that start the coroutine of this name.</summary>
        private static List<string> CallersOf(string name)
        {
            return GameMethods().Where(m => m.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == name && r.DeclaringType.Name == "CScoresSteam"))
                .Select(m => Outer(m.DeclaringType).Name + "." + m.Name).Distinct().ToList();
        }

        private static IEnumerable<MethodDefinition> GameMethods()
        {
            ModuleDefinition module = ModuleDefinition.ReadModule(typeof(CGameManager).Assembly.Location);
            return AllTypes(module.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).ToList();
        }

        private static IEnumerable<TypeDefinition> AllTypes(IEnumerable<TypeDefinition> types)
        {
            foreach (TypeDefinition t in types)
            {
                yield return t;
                foreach (TypeDefinition n in AllTypes(t.NestedTypes)) yield return n;
            }
        }
    }
}
