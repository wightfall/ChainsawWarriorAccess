using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using CWAccess.Installer;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// A broken line in a translation of the setup never stops an install halfway (a stray brace in the line that counts
    /// the copied files once stopped it after the files and before the loader): the line is shown in English, and the
    /// setup log names it for the translator.
    /// </summary>
    public sealed class SetupTranslationSafetyTests : IDisposable
    {
        private readonly TempGame game = new TempGame();
        private readonly ModInstaller inst;
        private readonly List<string> report = new List<string>();

        public SetupTranslationSafetyTests()
        {
            inst = new ModInstaller(game.Dir);
            Directory.CreateDirectory(Languages);
            SetupLog.FilePath = Path.Combine(game.Dir, "setup.log");
        }

        public void Dispose()
        {
            SetupText.Use(game.Dir, "en");
            SetupLog.FilePath = null;
            game.Dispose();
        }

        private string Languages => Path.Combine(inst.ModDir, "Languages");

        private void WriteLanguage(string code, string setupLines)
        {
            File.WriteAllText(Path.Combine(Languages, code + ".txt"), "# Language: Future\n[setup]\n" + setupLines, Encoding.UTF8);
        }

        [Fact]
        public void AnInstallFinishesAndShowsTheEnglishLineWhenATranslationHasAStrayBrace()
        {
            WriteLanguage("xx", "ev_files = Copié {0} fichiers { vers {1}\nev_patched = Chargeur ajouté.\n");
            Assert.True(SetupText.Use(game.Dir, "xx"));
            inst.Install(TempGame.Package(), report.Add);
            Assert.Equal(LoaderState.Ready, inst.CheckLoader());
            Assert.Equal(new[] { "Copied 2 files to " + inst.ModDir + ".", "Chargeur ajouté." }, report);
        }

        /// <summary>A placeholder number too big to read makes the translation lookup itself fail; the install still finishes.</summary>
        [Fact]
        public void ATranslationWithAPlaceholderTooBigToReadDoesNotStopAnInstall()
        {
            WriteLanguage("xx", "ev_files = {99999999999} {0} {1}\n");
            Assert.True(SetupText.Use(game.Dir, "xx"));
            inst.Install(TempGame.Package(), report.Add);
            Assert.Equal(LoaderState.Ready, inst.CheckLoader());
            Assert.Equal("Added the mod's loader to the game. The original file is kept as Assembly-CSharp.dll.cwaccess-original.", report.Last());
        }

        [Fact]
        public void TheSetupLogNamesTheLinesOfALanguageItCannotUse()
        {
            File.Copy(Path.Combine(TestPaths.ModSource, "Languages", "template.txt"), Path.Combine(Languages, "template.txt"));
            WriteLanguage("xx", "ev_files = Copié {0} fichiers { vers {1}\nev_game = Dossier du jeu\nev_installed = Version : {0}\nbtn_close = Fermer {\nev_checking =\n");
            SetupLog.CheckLanguage(game.Dir, "xx");
            string[] lines = SetupLog.Lines;
            Assert.Equal(2, lines.Length);
            Assert.Contains(lines, l => l.Contains("xx.txt, ev_files: a { or }"));
            Assert.Contains(lines, l => l.Contains("xx.txt, ev_game: its {0} {1} placeholders differ"));
            Assert.Contains("ev_files", File.ReadAllText(SetupLog.FilePath, Encoding.UTF8));
        }

        /// <summary>Without Languages\template.txt the English texts are unknown, but a line that cannot be filled in is still named.</summary>
        [Fact]
        public void WithoutTheTemplateABrokenLineIsStillNamed()
        {
            WriteLanguage("xx", "ev_files = Copié {0} fichiers { vers {1}\n");
            Assert.Equal(new[] { "ev_files: a { or } that is not part of a placeholder" }, inst.UnusableSetupTexts("xx"));
            Assert.Empty(inst.UnusableSetupTexts("zz"));
            Assert.Empty(inst.UnusableSetupTexts("..\\xx"));
        }

        /// <summary>Every shipped language can be used whole by the setup: no line of its [setup] section falls back to English.</summary>
        [Fact]
        public void EveryLineOfTheShippedTranslationsCanBeUsed()
        {
            string source = Path.Combine(TestPaths.ModSource, "Languages");
            File.Copy(Path.Combine(source, "template.txt"), Path.Combine(Languages, "template.txt"));
            foreach (string path in Directory.GetFiles(source, "*.txt").Where(p => !p.EndsWith("template.txt")))
            {
                File.Copy(path, Path.Combine(Languages, Path.GetFileName(path)), true);
                string code = Path.GetFileNameWithoutExtension(path);
                List<string> unusable = inst.UnusableSetupTexts(code);
                Assert.True(unusable.Count == 0, code + ": " + string.Join("; ", unusable));
            }
        }

        /// <summary>A game folder in a temporary folder: the game's own DLLs, copied (only read) from the real game.</summary>
        private sealed class TempGame : IDisposable
        {
            public readonly string Dir = TestPaths.NewTempDir();

            public TempGame()
            {
                string managed = Path.Combine(Dir, ModInstaller.DataDir, "Managed");
                Directory.CreateDirectory(managed);
                File.WriteAllText(Path.Combine(Dir, ModInstaller.GameExe), string.Empty);
                foreach (string dll in new[] { "UnityEngine.dll", "Assembly-CSharp-firstpass.dll" }) File.Copy(Path.Combine(TestPaths.Managed, dll), Path.Combine(managed, dll));
                File.Copy(TestPaths.OriginalAssembly, Path.Combine(managed, "Assembly-CSharp.dll"));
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
