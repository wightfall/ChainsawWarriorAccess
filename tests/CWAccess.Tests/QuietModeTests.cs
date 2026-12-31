using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using CWAccess.Installer;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// Quiet mode (--quiet), which a script runs without a window: it installs, uninstalls and stops with the exit code
    /// the README lists, on a fake game folder in a temporary folder. It never looks for, patches or starts the real
    /// game: the folder search, Steam and the "is the game running" question are replaced here.
    /// </summary>
    public sealed class QuietModeTests : IDisposable
    {
        private readonly TempGame game = new TempGame();
        private readonly List<string> printed = new List<string>();
        private readonly List<bool> started = new List<bool>();

        public QuietModeTests()
        {
            SetupLog.FilePath = Path.Combine(game.Dir, "setup.log");
        }

        public void Dispose()
        {
            SetupLog.FilePath = null;
            game.Dispose();
        }

        [Fact]
        public void TheSetupLogWritesTheGregorianYearOnAThaiWindows()
        {
            // Thai Windows formats dates in the Buddhist calendar (2569 for 2026): seen in the setup log of this PC.
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = new CultureInfo("th-TH");
            string thaiYear = DateTime.Now.ToString("yyyy");
            try
            {
                SetupLog.Write("A line.");
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
            string year = DateTime.Now.Year.ToString(CultureInfo.InvariantCulture);
            Assert.NotEqual(year, thaiYear);
            string text = File.ReadAllText(SetupLog.FilePath);
            Assert.Contains(", " + year + "-", text);
            Assert.DoesNotContain(thaiYear + "-", text);
        }

        private ModInstaller Installer => new ModInstaller(game.Dir);

        /// <summary>Quiet mode's contact with the computer, all of it fake: finding the real game fails the test.</summary>
        private QuietHost Host(Stream package = null)
        {
            string setup = Path.Combine(game.Dir, "downloads", ModInstaller.SetupName);
            Directory.CreateDirectory(Path.GetDirectoryName(setup));
            File.WriteAllText(setup, "the setup program");
            return new QuietHost
            {
                FindGame = extra => throw new InvalidOperationException("quiet mode looked for the real game"),
                GameRunning = () => false,
                OpenPackage = () => package,
                SetupPath = setup,
                StartGame = pressPlay =>
                {
                    started.Add(pressPlay);
                    return true;
                },
                Print = printed.Add,
            };
        }

        private int Run(QuietHost host, params string[] args)
        {
            return QuietMode.Run(Options.Parse(args), host);
        }

        /// <summary>A script installs the mod without a window: files, loader, updater copy, language, and the game started.</summary>
        [Fact]
        public void QuietModeInstallsIntoTheFolderGivenAndCopiesItselfAsTheUpdater()
        {
            Assert.Equal(ExitCode.Done, Run(Host(TempGame.Package()), "--quiet", "--game", game.Dir, "--mod-language", "th", "--start-game"));
            ModInstaller inst = Installer;
            Assert.Equal(LoaderState.Ready, inst.CheckLoader());
            Assert.Equal("the setup program", File.ReadAllText(inst.UpdaterPath));
            Assert.Equal("th", inst.ReadLanguage());
            Assert.Equal(new[] { true }, started);
            Assert.Contains(printed, l => l == "Copied 3 files to " + inst.ModDir + ".");
            Assert.Equal("Done.", printed.Last());
            // Quiet mode has no window: what it did is in the setup log too.
            Assert.Contains("Copied 3 files to", File.ReadAllText(SetupLog.FilePath));
        }

        /// <summary>A mistyped --game, or --game without a folder, never sends quiet mode to another copy of the game.</summary>
        [Fact]
        public void AFolderThatIsNoGameIsNeverSwappedForAnother()
        {
            string notGame = Path.Combine(game.Dir, "not-a-game");
            Directory.CreateDirectory(notGame);
            Assert.Equal(ExitCode.NoGame, Run(Host(TempGame.Package()), "--quiet", "--game", notGame));
            Assert.Equal(ExitCode.NoGame, Run(Host(TempGame.Package()), "/s", "/game"));
            Assert.Empty(Directory.GetFileSystemEntries(notGame));
            Assert.False(Installer.HasModFiles);
            Assert.Equal(new[] { "Not a Chainsaw Warrior folder (it has no CWSteamPC.exe): " + notGame + ". Nothing was changed.", "--game needs the game's folder after it. Nothing was changed." }, printed);
        }

        /// <summary>Without --game quiet mode looks next to itself and in the folder above (then Steam's libraries).</summary>
        [Fact]
        public void WithoutAFolderQuietModeLooksNextToItselfAndSaysTwoWhenNothingIsFound()
        {
            QuietHost host = Host(TempGame.Package());
            var asked = new List<string>();
            host.FindGame = extra =>
            {
                asked.AddRange(extra);
                return null;
            };
            Assert.Equal(ExitCode.NoGame, Run(host, "--quiet"));
            Assert.Equal(new[] { Path.GetDirectoryName(host.SetupPath), game.Dir }, asked);
            host.FindGame = extra => game.Dir;
            Assert.Equal(ExitCode.Done, Run(host, "--quiet"));
            Assert.True(Installer.IsPatched);
        }

        [Fact]
        public void WhileTheGameRunsQuietModeSaysThreeAndChangesNothing()
        {
            QuietHost host = Host(TempGame.Package());
            host.GameRunning = () => true;
            Assert.Equal(ExitCode.GameRunning, Run(host, "--quiet", "--game", game.Dir));
            Assert.False(Installer.HasModFiles);
            Assert.Equal(game.Original, File.ReadAllBytes(Installer.AssemblyPath));
        }

        /// <summary>--quiet --uninstall puts the game's file back and keeps the player's settings for a later install.</summary>
        [Fact]
        public void QuietUninstallRemovesTheModAndKeepsTheSettings()
        {
            Assert.Equal(ExitCode.Done, Run(Host(TempGame.Package()), "-s", "--game", game.Dir));
            ModInstaller inst = Installer;
            string ini = Path.Combine(inst.ModDir, "CWAccess.ini");
            File.WriteAllText(ini, "AnnounceDice = False\n");
            Assert.Equal(ExitCode.Done, Run(Host(), "--quiet", "--uninstall", "--game", game.Dir));
            Assert.Equal(LoaderState.Off, inst.CheckLoader());
            Assert.Equal(game.Original, File.ReadAllBytes(inst.AssemblyPath));
            Assert.Equal(new[] { ini }, Directory.GetFiles(inst.ModDir, "*", SearchOption.AllDirectories));
        }

        [Fact]
        public void UninstallingAGameWithoutTheModSaysSoAndChangesNothing()
        {
            Assert.Equal(ExitCode.Done, Run(Host(), "--quiet", "--uninstall", "--game", game.Dir));
            Assert.Contains(printed, l => l.StartsWith("Nothing to uninstall"));
            Assert.Equal(game.Original, File.ReadAllBytes(Installer.AssemblyPath));
            Assert.False(Directory.Exists(Installer.ModDir));
        }

        [Fact]
        public void WithoutAPackageOrTheModsFilesQuietModeSaysFour()
        {
            Assert.Equal(ExitCode.NoPackage, Run(Host(), "--quiet", "--game", game.Dir));
            Assert.False(Installer.HasModFiles);
        }

        /// <summary>Run from an extracted release zip (no package built in), quiet mode sets up the loader for the files there.</summary>
        [Fact]
        public void WithTheModsFilesInPlaceQuietModeSetsUpTheLoader()
        {
            ModInstaller inst = Installer;
            Directory.CreateDirectory(inst.ModDir);
            File.Copy(typeof(CWAccess.Boot.Loader).Assembly.Location, Path.Combine(inst.ModDir, ModInstaller.BootDll));
            Assert.Equal(ExitCode.Done, Run(Host(), "--quiet", "--game", game.Dir));
            Assert.True(inst.IsPatched);
        }

        /// <summary>
        /// An older setup run by a script does not take a newer mod back: quiet mode says 6 and changes nothing, as the
        /// window asks first; --force installs the setup's version anyway.
        /// </summary>
        [Fact]
        public void QuietModeDoesNotPutAnOlderVersionOverANewerOneUnlessForced()
        {
            Assert.Equal(ExitCode.Done, Run(Host(TempGame.Package()), "--quiet", "--game", game.Dir));
            ModInstaller inst = Installer;
            Version installed = inst.InstalledVersion;
            Assert.NotNull(installed);
            string ini = Path.Combine(inst.ModDir, "CWAccess.ini");
            File.WriteAllText(ini, "AnnounceDice = False\n");

            QuietHost older = Host(TempGame.Package());
            older.OwnVersion = () => new Version(0, 0, 1, 0);
            Assert.Equal(ExitCode.NewerInstalled, Run(older, "--quiet", "--game", game.Dir, "--mod-language", "th"));
            Assert.Equal(installed, inst.InstalledVersion);
            Assert.Equal("AnnounceDice = False\n", File.ReadAllText(ini));
            Assert.Contains(printed, l => l.Contains("--force"));

            QuietHost forced = Host(TempGame.Package());
            forced.OwnVersion = () => new Version(0, 0, 1, 0);
            Assert.Equal(ExitCode.Done, Run(forced, "--quiet", "--force", "--game", game.Dir));
        }

        /// <summary>
        /// After a Steam update took the loader away, an older setup still repairs the game: the newer mod's files stay as
        /// they are, and only its loader is put back (README, "After a Steam update").
        /// </summary>
        [Theory]
        [InlineData(LoaderState.Gone)]
        [InlineData(LoaderState.BootMissing)]
        public void AnOlderSetupPutsTheLoaderOfANewerModBack(LoaderState broken)
        {
            Assert.Equal(ExitCode.Done, Run(Host(TempGame.Package()), "--quiet", "--game", game.Dir));
            ModInstaller inst = Installer;
            string notes = Path.Combine(inst.ModDir, "CWAccess-README.md");
            File.WriteAllText(notes, "the newer version's");
            if (broken == LoaderState.Gone) File.WriteAllBytes(inst.AssemblyPath, game.Original);
            else File.Delete(Path.Combine(inst.ManagedDir, ModInstaller.BootDll));
            Assert.Equal(broken, inst.CheckLoader());

            QuietHost older = Host(TempGame.Package());
            older.OwnVersion = () => new Version(0, 0, 1, 0);
            Assert.Equal(ExitCode.Done, Run(older, "--quiet", "--game", game.Dir));
            Assert.Equal(LoaderState.Ready, inst.CheckLoader());
            Assert.Equal("the newer version's", File.ReadAllText(notes));
            Assert.DoesNotContain(printed, l => l.Contains("Nothing was changed"));
        }

        /// <summary>
        /// "D:" (and "D:\" typed with one backslash before its quote, which arrives as D:) is the drive, not the folder
        /// Windows remembers for it: that one could be a copy of the game nobody named.
        /// </summary>
        [Fact]
        public void ADriveAloneIsNotTheFolderInUseOnIt()
        {
            string before = Environment.CurrentDirectory, drive = game.Dir.Substring(0, 2);
            Environment.CurrentDirectory = game.Dir;
            try
            {
                Assert.Equal(game.Dir, Path.GetFullPath(drive));
                Assert.Null(ModInstaller.ResolveGameFolder(drive, null));
                Assert.Equal(ExitCode.NoGame, Run(Host(TempGame.Package()), "--quiet", "--game", drive + "\""));
            }
            finally
            {
                Environment.CurrentDirectory = before;
            }
            Assert.False(Installer.HasModFiles);
        }

        /// <summary>A game folder given with a backslash at its end is the same folder, and is shown without it.</summary>
        [Fact]
        public void AGameFolderEndingInABackslashIsTheSameFolder()
        {
            Assert.Equal(ExitCode.Done, Run(Host(TempGame.Package()), "--quiet", "--game", game.Dir + "\\"));
            Assert.Contains("Game folder: " + game.Dir, printed);
            Assert.Equal(game.Dir, ModInstaller.ResolveGameFolder(game.Dir + "\\", null));
        }

        /// <summary>
        /// The setup started again as administrator gets the folder quoted as Windows reads it back: a backslash before the
        /// closing quote is doubled, or it would swallow the quote and every option after it.
        /// </summary>
        [Fact]
        public void AFolderIsQuotedSoWindowsReadsItBackWhole()
        {
            Assert.Equal("\"D:\\Games\\CW\\\\\"", Options.Quote(@"D:\Games\CW\"));
            Assert.Equal("\"D:\\My Games\\CW\"", Options.Quote(@"D:\My Games\CW"));
            Assert.Equal("\"\"", Options.Quote(null));
        }

        /// <summary>
        /// --game "D:\Games\CW\" typed like that: Windows takes the \" as a quote in the folder's name and hands over the
        /// options after it in one piece with it. The folder ends at the quote, and those options still count.
        /// </summary>
        [Fact]
        public void AFolderTypedWithABackslashBeforeItsQuoteKeepsTheOptionsAfterIt()
        {
            Options o = Options.Parse(new[] { "--force", "--game", "D:\\My Games\\CW\" --quiet --mod-language th", "--start-game" });
            Assert.Equal(@"D:\My Games\CW", o.GameDir);
            Assert.Equal("th", o.ModLanguage);
            Assert.True(o.Force && o.Quiet && o.StartGame);
            Assert.Equal(@"D:\Games\CW", Options.Parse(new[] { "--game", "D:\\Games\\CW\" " }).GameDir);
            Assert.Equal(ExitCode.Done, Run(Host(TempGame.Package()), "--quiet", "--game", game.Dir + "\""));
        }

        /// <summary>--mod-language takes a language code only: anything else could write other settings into CWAccess.ini.</summary>
        [Theory]
        [InlineData("th\nCommandFile = true")]
        [InlineData("th\n")]
        [InlineData("..\\evil")]
        [InlineData("")]
        public void AModLanguageThatIsNoLanguageCodeChangesNothing(string code)
        {
            Assert.Equal(ExitCode.Failed, Run(Host(TempGame.Package()), "--quiet", "--game", game.Dir, "--mod-language", code));
            Assert.False(Installer.HasModFiles);
        }

        /// <summary>
        /// When Windows refuses to write the game's file, quiet mode says 5 (run it as administrator) and the game is as it
        /// was; once the file can be written, running the setup again finishes the install.
        /// </summary>
        [Fact]
        public void WhenWindowsRefusesToWriteQuietModeSaysFive()
        {
            ModInstaller inst = Installer;
            File.SetAttributes(inst.AssemblyPath, FileAttributes.ReadOnly);
            try
            {
                Assert.Equal(ExitCode.AccessDenied, Run(Host(TempGame.Package()), "--quiet", "--game", game.Dir));
                Assert.Equal(game.Original, File.ReadAllBytes(inst.AssemblyPath));
                Assert.False(inst.IsPatched);
                File.SetAttributes(inst.AssemblyPath, FileAttributes.Normal);
                Assert.Equal(ExitCode.Done, Run(Host(TempGame.Package()), "--quiet", "--game", game.Dir));
                Assert.True(inst.IsPatched);
                Assert.Equal(game.Original, File.ReadAllBytes(inst.BackupPath));
                inst.Uninstall(keepSettings: false, report: null);
                Assert.Equal(game.Original, File.ReadAllBytes(inst.AssemblyPath));
                Assert.False(File.Exists(inst.BackupPath));
            }
            finally
            {
                File.SetAttributes(inst.AssemblyPath, FileAttributes.Normal);
            }
        }

        [Fact]
        public void EveryOptionAndItsOtherSpellingsAreUnderstood()
        {
            foreach (string q in new[] { "--quiet", "/quiet", "-quiet", "--s", "/s", "-s", "/S", "--QUIET" }) Assert.True(Options.Parse(new[] { q }).Quiet, q);
            foreach (string i in new[] { "--install", "/install", "-install", "/INSTALL" }) Assert.True(Options.Parse(new[] { i }).InstallNow, i);
            foreach (string u in new[] { "--uninstall", "/uninstall", "-uninstall" }) Assert.True(Options.Parse(new[] { u }).Uninstall, u);
            foreach (string s in new[] { "--start-game", "/start-game", "-start-game" }) Assert.True(Options.Parse(new[] { s }).StartGame, s);
            foreach (string f in new[] { "--force", "/force", "-force", "/FORCE" }) Assert.True(Options.Parse(new[] { f }).Force, f);
            Assert.False(Options.Parse(new[] { "--quiet" }).Force);
            Assert.Equal(@"D:\Games\CW", Options.Parse(new[] { "/game", "\"D:\\Games\\CW\"" }).GameDir);
            Assert.Equal("th", Options.Parse(new[] { "-mod-language", "th" }).ModLanguage);
            Assert.Equal(string.Empty, Options.Parse(new[] { "--game" }).GameDir);
            Assert.Null(Options.Parse(new[] { "--install" }).GameDir);
            Assert.Null(Options.Parse(new[] { "--mod-language" }).ModLanguage);
            foreach (string u in new[] { "--update", "/update", "-update" })
            {
                Assert.True(Options.Parse(new[] { u }).Update, u);
                Assert.True(Options.Parse(new[] { u }).InstallNow, u);
            }
            Assert.False(Options.Parse(new[] { "--install" }).Update);
            foreach (string r in new[] { "--repair", "/repair", "-repair" })
            {
                Assert.True(Options.Parse(new[] { r }).Repair, r);
                Assert.False(Options.Parse(new[] { r }).InstallNow, r);
            }
        }

        /// <summary>
        /// --repair puts only the loader back, whatever version the setup holds: the mod's own files stay as they are, and
        /// without the mod nothing is installed.
        /// </summary>
        [Fact]
        public void RepairSetsUpOnlyTheLoader()
        {
            ModInstaller inst = Installer;
            QuietHost host = Host(TempGame.Package());
            Assert.Equal(ExitCode.Failed, Run(host, "--quiet", "--repair", "--game", game.Dir));
            Assert.Equal(LoaderState.Off, inst.CheckLoader());

            Assert.Equal(ExitCode.Done, Run(Host(TempGame.Package()), "--quiet", "--game", game.Dir));
            File.WriteAllBytes(inst.AssemblyPath, game.Original);
            string mine = Path.Combine(inst.ModDir, "Languages", "th.txt");
            File.WriteAllText(mine, "# Language: newer\n");
            Assert.Equal(LoaderState.Gone, inst.CheckLoader());
            Assert.Equal(ExitCode.Done, Run(Host(TempGame.Package()), "--quiet", "--repair", "--game", game.Dir));
            Assert.Equal(LoaderState.Ready, inst.CheckLoader());
            Assert.Equal("# Language: newer\n", File.ReadAllText(mine));
        }

        /// <summary>
        /// The setup started again as administrator goes on with what it was doing: an update from GitHub is still an
        /// update (not an install of the older version built into the setup), with the same folder and choices.
        /// </summary>
        [Fact]
        public void TheRestartAsAdministratorGoesOnWithTheSameInstall()
        {
            const string folder = "D:\\My Games\\CW";
            Assert.Equal("--update --game \"D:\\My Games\\CW\" --mod-language auto --start-game", Options.ForInstall(folder, true, "auto", true));
            Assert.Equal("--install --game \"D:\\My Games\\CW\"", Options.ForInstall(folder, false, null, false));
            Assert.Equal("--uninstall --game \"D:\\My Games\\CW\"", Options.ForUninstall(folder));
            Assert.Equal("--repair --game \"D:\\My Games\\CW\" --mod-language th --start-game", Options.ForRepair(folder, "th", true));
            Assert.Equal("--repair --game \"D:\\My Games\\CW\"", Options.ForRepair(folder, null, false));
        }

        /// <summary>The README lists every option, its other spellings and every exit code of quiet mode.</summary>
        [Fact]
        public void TheReadmeNamesEveryOptionAndExitCode()
        {
            string readme = File.ReadAllText(Path.Combine(TestPaths.Root, "README.md"), Encoding.UTF8);
            foreach (string option in new[] { "--install", "--uninstall", "--quiet", "--game", "--mod-language", "--start-game", "--force", "--update", "--repair", "/s", "-s", "--s", "/install", "-install" })
            {
                Assert.True(readme.Contains("`" + option), option);
            }
            foreach (FieldInfo f in typeof(ExitCode).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                Assert.True(readme.Contains("| " + f.GetValue(null) + " |"), f.Name);
            }
        }

        /// <summary>A game folder in a temporary folder: the game's own DLLs, copied (only read) from the real game.</summary>
        private sealed class TempGame : IDisposable
        {
            public readonly string Dir = TestPaths.NewTempDir();
            public readonly byte[] Original;

            public TempGame()
            {
                string managed = Path.Combine(Dir, ModInstaller.DataDir, "Managed");
                Directory.CreateDirectory(managed);
                File.WriteAllText(Path.Combine(Dir, ModInstaller.GameExe), string.Empty);
                foreach (string dll in new[] { "UnityEngine.dll", "Assembly-CSharp-firstpass.dll" }) File.Copy(Path.Combine(TestPaths.Managed, dll), Path.Combine(managed, dll));
                File.Copy(TestPaths.OriginalAssembly, Path.Combine(managed, "Assembly-CSharp.dll"));
                Original = File.ReadAllBytes(Path.Combine(managed, "Assembly-CSharp.dll"));
            }

            /// <summary>A release package: the loader, the mod and a language file.</summary>
            public static MemoryStream Package()
            {
                var ms = new MemoryStream();
                using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
                {
                    Add(zip, "CWAccess/" + ModInstaller.BootDll, File.ReadAllBytes(typeof(CWAccess.Boot.Loader).Assembly.Location));
                    Add(zip, "CWAccess/CWAccess.dll", File.ReadAllBytes(typeof(CWAccess.Entry).Assembly.Location));
                    Add(zip, "CWAccess/Languages/th.txt", Encoding.UTF8.GetBytes("# Language: ไทย\n"));
                }
                ms.Position = 0;
                return ms;
            }

            private static void Add(ZipArchive zip, string name, byte[] bytes)
            {
                using (Stream s = zip.CreateEntry(name).Open()) s.Write(bytes, 0, bytes.Length);
            }

            public void Dispose()
            {
                // A file Cecil read can stay locked for a moment; read-only files are made writable first.
                for (int i = 0; i < 30 && Directory.Exists(Dir); i++)
                {
                    try
                    {
                        foreach (string f in Directory.GetFiles(Dir, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
                        Directory.Delete(Dir, true);
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    {
                        Thread.Sleep(100);
                    }
                }
            }
        }
    }
}
