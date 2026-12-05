using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using CWAccess.Installer;
using Mono.Cecil;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// A Steam update or "Verify integrity of game files" puts back the game's own Assembly-CSharp.dll, which removes the
    /// mod's loader without anything in the game noticing. The setup notices, sets the mod up again with the files that
    /// are there (the player's settings stay), and keeps the updated game file as the original.
    /// </summary>
    public sealed class SteamUpdateTests : IDisposable
    {
        private readonly TempGame game = new TempGame();
        private readonly ModInstaller inst;

        public SteamUpdateTests()
        {
            inst = new ModInstaller(game.Dir);
            inst.Install(TempGame.Package(), null);
        }

        public void Dispose()
        {
            game.Dispose();
        }

        [Fact]
        public void AfterASteamUpdateTheSetupNoticesTheLoaderIsGone()
        {
            Assert.Equal(LoaderState.Ready, inst.CheckLoader());
            File.WriteAllBytes(inst.AssemblyPath, game.Original);
            Assert.Equal(LoaderState.Gone, inst.CheckLoader());
            Assert.False(inst.IsPatched);
            Assert.NotNull(inst.InstalledVersion);
        }

        [Fact]
        public void SettingUpAgainKeepsTheSettingsAndTheUpdatedGameFileAsTheOriginal()
        {
            byte[] updated = game.Updated();
            File.WriteAllBytes(inst.AssemblyPath, updated);
            inst.WriteLanguage("th");
            inst.SetUpLoader(null);
            Assert.Equal(LoaderState.Ready, inst.CheckLoader());
            Assert.Equal(updated, File.ReadAllBytes(inst.BackupPath));
            Assert.Equal("th", inst.ReadLanguage());
            // Uninstalling now puts back the updated file, not the one from before the update.
            inst.Uninstall(keepSettings: true, report: null);
            Assert.Equal(updated, File.ReadAllBytes(inst.AssemblyPath));
        }

        /// <summary>Uninstalling after an update without setting up again keeps the new game file (the old original would not fit).</summary>
        [Fact]
        public void UninstallingAfterASteamUpdateKeepsTheNewGameFile()
        {
            byte[] updated = game.Updated();
            File.WriteAllBytes(inst.AssemblyPath, updated);
            inst.Uninstall(keepSettings: false, report: null);
            Assert.Equal(updated, File.ReadAllBytes(inst.AssemblyPath));
            Assert.False(File.Exists(inst.BackupPath));
            Assert.False(Directory.Exists(inst.ModDir));
        }

        /// <summary>The game still calls the loader but its file was removed (by a virus scanner, say): noticed and put back.</summary>
        [Fact]
        public void AMissingLoaderFileIsNoticedAndPutBack()
        {
            File.Delete(Path.Combine(inst.ManagedDir, ModInstaller.BootDll));
            Assert.Equal(LoaderState.BootMissing, inst.CheckLoader());
            inst.SetUpLoader(null);
            Assert.Equal(LoaderState.Ready, inst.CheckLoader());
        }

        /// <summary>The window asks about a game file that cannot be read without failing; uninstall then removes nothing.</summary>
        [Fact]
        public void AGameFileThatCannotBeReadIsReportedAndNothingIsRemoved()
        {
            File.WriteAllText(inst.AssemblyPath, "not a program");
            Assert.Equal(LoaderState.Unreadable, inst.CheckLoader());
            Assert.False(inst.IsPatched);
            Assert.ThrowsAny<Exception>(() => inst.Uninstall(keepSettings: false, report: null));
            Assert.True(File.Exists(inst.BackupPath));
            Assert.True(File.Exists(Path.Combine(inst.ModDir, "CWAccess.dll")));
        }

        /// <summary>A game version without CUIManager.Initialise is left exactly as it was, with no backup made of it.</summary>
        [Fact]
        public void AGameVersionTheSetupDoesNotKnowIsLeftAsItWas()
        {
            inst.Uninstall(keepSettings: false, report: null);
            byte[] unknown = File.ReadAllBytes(Path.Combine(inst.ManagedDir, "Assembly-CSharp-firstpass.dll"));
            File.WriteAllBytes(inst.AssemblyPath, unknown);
            Assert.False(inst.IsPatched);
            Assert.Equal(LoaderState.Off, inst.CheckLoader());
            InvalidOperationException e = Assert.Throws<InvalidOperationException>(() => inst.Install(TempGame.Package(), null));
            Assert.Contains("unknown game version", e.Message);
            Assert.Equal(unknown, File.ReadAllBytes(inst.AssemblyPath));
            Assert.False(File.Exists(inst.BackupPath));
        }

        /// <summary>A game folder in a temporary folder: the game's own DLLs, copied (only read) from the real game.</summary>
        private sealed class TempGame : IDisposable
        {
            public readonly string Dir = TestPaths.NewTempDir();
            public readonly byte[] Original;

            public TempGame()
            {
                Directory.CreateDirectory(Managed);
                File.WriteAllText(Path.Combine(Dir, ModInstaller.GameExe), string.Empty);
                foreach (string dll in new[] { "UnityEngine.dll", "Assembly-CSharp-firstpass.dll" }) File.Copy(Path.Combine(TestPaths.Managed, dll), Path.Combine(Managed, dll));
                File.Copy(TestPaths.OriginalAssembly, Path.Combine(Managed, "Assembly-CSharp.dll"));
                Original = File.ReadAllBytes(Path.Combine(Managed, "Assembly-CSharp.dll"));
            }

            private string Managed => Path.Combine(Dir, ModInstaller.DataDir, "Managed");

            /// <summary>The game's file as a Steam update would bring it: the original with a change.</summary>
            public byte[] Updated()
            {
                var resolver = new DefaultAssemblyResolver();
                resolver.AddSearchDirectory(Managed);
                using (var original = new MemoryStream(Original))
                using (ModuleDefinition module = ModuleDefinition.ReadModule(original, new ReaderParameters { AssemblyResolver = resolver }))
                using (var updated = new MemoryStream())
                {
                    module.Types.Add(new TypeDefinition("SteamUpdate", "Marker", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed, module.TypeSystem.Object));
                    module.Write(updated);
                    return updated.ToArray();
                }
            }

            /// <summary>A release package: the loader and the mod.</summary>
            public static MemoryStream Package()
            {
                var ms = new MemoryStream();
                using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
                {
                    Add(zip, "CWAccess/" + ModInstaller.BootDll, File.ReadAllBytes(typeof(CWAccess.Boot.Loader).Assembly.Location));
                    Add(zip, "CWAccess/CWAccess.dll", File.ReadAllBytes(typeof(CWAccess.Entry).Assembly.Location));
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
