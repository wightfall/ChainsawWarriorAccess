using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using CWAccess.Installer;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// Installing, updating and uninstalling on a fake game folder when a file is missing or in use: the setup stops
    /// before it changes the game, or finishes and names what it had to leave. The game is never left half changed.
    /// </summary>
    public sealed class InstallUpdateUninstallTests : IDisposable
    {
        private readonly TempGame game = new TempGame();
        private readonly ModInstaller inst;
        private readonly List<string> log = new List<string>();

        public InstallUpdateUninstallTests()
        {
            inst = new ModInstaller(game.Dir);
        }

        public void Dispose()
        {
            game.Dispose();
        }

        [Fact]
        public void APackageWithoutTheLoaderStopsBeforeTheGameIsChanged()
        {
            FileNotFoundException e = Assert.Throws<FileNotFoundException>(() => inst.Install(TempGame.Package(false), null));
            Assert.Contains(ModInstaller.BootDll, e.Message);
            Assert.Equal(game.Original, File.ReadAllBytes(inst.AssemblyPath));
            Assert.False(File.Exists(inst.BackupPath));
            Assert.False(File.Exists(Path.Combine(inst.ManagedDir, ModInstaller.BootDll)));
        }

        [Fact]
        public void AGameFolderWithoutItsAssemblyCSharpIsNamedAndNothingIsAddedToTheGame()
        {
            File.Delete(inst.AssemblyPath);
            FileNotFoundException e = Assert.Throws<FileNotFoundException>(() => inst.Install(TempGame.Package(true), null));
            Assert.Contains("Assembly-CSharp.dll", e.Message);
            Assert.False(File.Exists(Path.Combine(inst.ManagedDir, ModInstaller.BootDll)));
            // The mod's files are there, the game does not start them: the window offers to set the mod up again.
            Assert.Equal(LoaderState.Gone, inst.CheckLoader());
        }

        /// <summary>An update stops before it changes any file when one is in use, so old and new files are never mixed.</summary>
        [Fact]
        public void AnUpdateWithAModFileInUseStopsBeforeChangingAnyFile()
        {
            inst.Install(TempGame.Package(true, ("CWAccess/a.txt", "old"), ("CWAccess/b.txt", "old")), null);
            string a = Path.Combine(inst.ModDir, "a.txt"), b = Path.Combine(inst.ModDir, "b.txt");
            using (new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                IOException e = Assert.Throws<IOException>(() => inst.Install(TempGame.Package(true, ("CWAccess/a.txt", "new"), ("CWAccess/b.txt", "new")), null));
                Assert.Contains(Path.Combine(ModInstaller.ModFolder, "b.txt"), e.Message);
                Assert.Equal("old", File.ReadAllText(a));
            }
            inst.Install(TempGame.Package(true, ("CWAccess/a.txt", "new"), ("CWAccess/b.txt", "new")), null);
            Assert.Equal("new", File.ReadAllText(a));
            Assert.Equal("new", File.ReadAllText(b));
        }

        /// <summary>A file in use does not stop an uninstall: the game's file is put back, the rest removed, the file named.</summary>
        [Fact]
        public void UninstallLeavesAFileInUseBehindNamesItAndRemovesTheRest()
        {
            inst.Install(TempGame.Package(true, ("CWAccess/a.txt", "x"), ("CWAccess/Languages/th.txt", "x")), null);
            string held = Path.Combine(inst.ModDir, "Languages", "th.txt");
            using (new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                inst.Uninstall(keepSettings: false, report: log.Add);
            }
            Assert.Equal(LoaderState.Off, inst.CheckLoader());
            Assert.Equal(game.Original, File.ReadAllBytes(inst.AssemblyPath));
            Assert.Equal(new[] { held }, Directory.GetFiles(inst.ModDir, "*", SearchOption.AllDirectories));
            Assert.Contains(log, l => l.StartsWith(Path.Combine(ModInstaller.ModFolder, "Languages", "th.txt") + " is in use"));
            Assert.Equal("The mod was removed from the game.", log.Last());
        }

        /// <summary>The copies of the saves that backupsaves made are the player's: they outlive the mod, with its settings or without.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void UninstallNeverDeletesTheCopiesOfThePlayersSaves(bool keepSettings)
        {
            Assert.Equal(DebugCommands.SaveBackupFolder, ModInstaller.SaveBackupFolder);
            inst.Install(TempGame.Package(true, ("CWAccess/Languages/th.txt", "x")), null);
            string ini = Path.Combine(inst.ModDir, "CWAccess.ini");
            string backup = Path.Combine(inst.ModDir, ModInstaller.SaveBackupFolder, "20261220-170000");
            string save = Path.Combine(backup, "save1.dat"), complete = Path.Combine(backup, "complete.txt");
            File.WriteAllText(ini, "AnnounceDice = False\n");
            Directory.CreateDirectory(backup);
            File.WriteAllText(save, "the player's game");
            File.WriteAllText(complete, "save2.dat\n");
            inst.Uninstall(keepSettings, log.Add);
            string[] kept = keepSettings ? new[] { ini, complete, save } : new[] { complete, save };
            Assert.Equal(kept.OrderBy(f => f, StringComparer.Ordinal), Directory.GetFiles(inst.ModDir, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal));
            Assert.Equal("the player's game", File.ReadAllText(save));
            Assert.Contains("The copies of your saves were kept, in " + Path.Combine(ModInstaller.ModFolder, ModInstaller.SaveBackupFolder) + ".", log);
            Assert.Equal("The mod was removed from the game.", log.Last());
        }

        /// <summary>Uninstalling with the setup that runs from the mod folder: it cannot delete itself, and says so.</summary>
        [Fact]
        public void TheRunningSetupIsLeftBehindAndNamed()
        {
            inst.Install(TempGame.Package(true), null);
            File.WriteAllText(inst.UpdaterPath, "the running setup");
            inst.RunningProgram = inst.UpdaterPath;
            inst.Uninstall(keepSettings: false, report: log.Add);
            Assert.Equal(new[] { inst.UpdaterPath }, Directory.GetFiles(inst.ModDir));
            Assert.Contains(log, l => l.StartsWith(Path.Combine(ModInstaller.ModFolder, ModInstaller.SetupName)));
        }

        [Fact]
        public void UninstallingAGameWithoutTheModChangesNothing()
        {
            Assert.False(inst.HasModFiles);
            inst.Uninstall(keepSettings: true, report: null);
            Assert.Equal(game.Original, File.ReadAllBytes(inst.AssemblyPath));
            Assert.False(Directory.Exists(inst.ModDir));
        }

        /// <summary>The game's first call in CUIManager.Initialise is exactly the loader's public static Start(), and no temporary file is left.</summary>
        [Fact]
        public void TheGameCallsTheLoadersStartAndNoTemporaryFileIsLeft()
        {
            inst.Install(TempGame.Package(true), null);
            Assert.Empty(Directory.GetFiles(inst.ManagedDir, "*.cwaccess-new"));
            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(inst.ManagedDir);
            using (ModuleDefinition module = ModuleDefinition.ReadModule(inst.AssemblyPath, new ReaderParameters { AssemblyResolver = resolver, InMemory = true }))
            {
                MethodDefinition initialise = module.GetType("CUIManager").Methods.Single(m => m.Name == "Initialise" && m.IsStatic && m.Parameters.Count == 1);
                Instruction first = initialise.Body.Instructions[0];
                Assert.Equal(OpCodes.Call, first.OpCode);
                var start = (MethodReference)first.Operand;
                Assert.Equal("CWAccess.Boot.Loader", start.DeclaringType.FullName);
                Assert.Equal("Start", start.Name);
                Assert.Empty(start.Parameters);
                Assert.False(start.HasThis);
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

            /// <summary>A release package: the loader (when boot is set), the mod and the files given.</summary>
            public static MemoryStream Package(bool boot, params (string Name, string Text)[] files)
            {
                var ms = new MemoryStream();
                using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
                {
                    if (boot) Add(zip, "CWAccess/" + ModInstaller.BootDll, File.ReadAllBytes(typeof(CWAccess.Boot.Loader).Assembly.Location));
                    Add(zip, "CWAccess/CWAccess.dll", File.ReadAllBytes(typeof(CWAccess.Entry).Assembly.Location));
                    foreach ((string name, string text) in files) Add(zip, name, Encoding.UTF8.GetBytes(text));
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
                for (int i = 0; i < 30 && Directory.Exists(Dir); i++)
                {
                    try
                    {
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
