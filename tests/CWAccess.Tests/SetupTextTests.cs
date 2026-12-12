using System;
using System.IO;
using System.Text;
using CWAccess.Installer;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The setup's texts never stop the setup: a broken translation, a text that cannot be filled in, or a language file
    /// that cannot be read gives English (or leaves the language out) instead of an error box.
    /// </summary>
    public class SetupTextTests
    {
        /// <summary>A game folder of its own with the given language files; English is put back afterwards.</summary>
        private sealed class Game : IDisposable
        {
            public Game(params string[] files)
            {
                Dir = TestPaths.NewTempDir();
                Languages = Path.Combine(Dir, ModInstaller.ModFolder, "Languages");
                Directory.CreateDirectory(Languages);
                for (int i = 0; i + 1 < files.Length; i += 2) File.WriteAllText(Path.Combine(Languages, files[i]), files[i + 1], Encoding.UTF8);
            }

            public string Dir { get; }

            public string Languages { get; }

            public void Dispose()
            {
                SetupText.Use(null, "en");
                Directory.Delete(Dir, true);
            }
        }

        /// <summary>A translation with a stray brace, or English that does not fit the values, is shown without an error.</summary>
        [Fact]
        public void TextsThatCannotBeFilledInFallBackToEnglish()
        {
            using (var g = new Game("xx.txt", "# Language: Broken\n[setup]\nev_game = Dossier {0} {\n"))
            {
                Assert.True(SetupText.Use(g.Dir, "xx"));
                Assert.Equal("Game folder: D:/G", SetupText.F("ev_game", "Game folder: {0}", "D:/G"));
                // More places than values: the English line as it is, not an exception.
                Assert.Equal("Installed {0} of {1}.", SetupText.F("no_such_key", "Installed {0} of {1}.", "x"));
                Assert.Equal("Fallback", SetupText.T(null, "Fallback"));
                Assert.Equal("Fallback {0}", SetupText.F(null, "Fallback {0}", null));
            }
        }

        /// <summary>
        /// A language file that is locked (being saved, say) is left out of the list and cannot be chosen, and the
        /// window goes on in the language it has.
        /// </summary>
        [Fact]
        public void ALockedLanguageFileIsLeftOut()
        {
            using (var g = new Game("th.txt", File.ReadAllText(TestPaths.Thai, Encoding.UTF8), "xx.txt", "# Language: Locked\n[setup]\nbtn_close = X\n"))
            {
                using (new FileStream(Path.Combine(g.Languages, "xx.txt"), FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    Assert.DoesNotContain(SetupText.Available(g.Dir), c => c.Code == "xx");
                    Assert.Contains(SetupText.Available(g.Dir), c => c.Code == "th");
                    Assert.False(SetupText.Use(g.Dir, "xx"));
                    Assert.Equal("en", SetupText.Current);
                }
            }
        }

        /// <summary>"EN" from the command line is English, like "en".</summary>
        [Fact]
        public void EnglishIsEnglishInAnyCase()
        {
            Assert.True(SetupText.Use(null, "EN"));
            Assert.Equal("en", SetupText.Current);
            Assert.Equal("Cl&ose", SetupText.T("btn_close", "Cl&ose"));
        }
    }
}
