using System;
using System.IO;
using System.Text;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// "Automatic" (F2, Language) speaks the computer's language whenever the mod has a file for it: any language a
    /// translator adds, however the file is named (sv.txt, pt-BR.txt, svenska.txt with "# Language: Svenska (Swedish)").
    /// </summary>
    public class LanguageChoiceTests : ModTest
    {
        private readonly string dir = TestPaths.NewTempDir();

        public override void Dispose()
        {
            base.Dispose();
            Directory.Delete(dir, true);
        }

        private void AddFile(string code, string header)
        {
            Directory.CreateDirectory(Path.Combine(dir, "Languages"));
            File.WriteAllText(Path.Combine(dir, "Languages", code + ".txt"), "# Language: " + header + "\nstate_on = ON " + code + "\n", Encoding.UTF8);
        }

        /// <summary>The language file "automatic" chooses on a computer in this language.</summary>
        private string Automatic(string system)
        {
            Loc.Init(dir, "en");
            Loc.SystemLanguageOverride = () => system;
            Loc.Use("auto");
            return Loc.Code;
        }

        [Fact]
        public void ASwedishComputerSpeaksTheSwedishFile()
        {
            AddFile("sv", "Svenska (Swedish)");
            AddFile("th", "ไทย (Thai)");
            Assert.Equal("sv", Automatic("Swedish"));
            Assert.Equal("ON sv", Loc.Get("state_on"));
            Assert.Equal("Svenska (Swedish)", Loc.LanguageName);
            Assert.Equal("th", Automatic("Thai"));
        }

        /// <summary>Every language Unity can report is known, so a file that names it in its header is found.</summary>
        [Fact]
        public void EveryLanguageUnityKnowsIsFoundByTheHeaderOfItsFile()
        {
            foreach (string name in Enum.GetNames(typeof(UnityEngine.SystemLanguage)))
            {
                if (name == "Unknown" || name == "English") continue;
                if (Directory.Exists(Path.Combine(dir, "Languages"))) Directory.Delete(Path.Combine(dir, "Languages"), true);
                AddFile("mine", "Test (" + name + ")");
                Assert.True(Automatic(name) == "mine", name + " is not matched to its file");
            }
        }

        [Theory]
        [InlineData("Portuguese", "pt", "pt")]
        [InlineData("Norwegian", "nb", "nb")]
        [InlineData("Hebrew", "iw", "iw")]
        [InlineData("Hugarian", "hu", "hu")]
        [InlineData("Hungarian", "hu", "hu")]
        [InlineData("SerboCroatian", "hr", "hr")]
        [InlineData("ChineseSimplified", "zh-CN", "zh-CN")]
        [InlineData("Chinese", "zh-TW", "zh-TW")]
        [InlineData("Portuguese", "pt-BR", "pt-BR")]
        [InlineData("hi-IN", "hi", "hi")]
        [InlineData("hi-IN", "hi-IN", "hi-IN")]
        [InlineData("German", "th", "en")]
        [InlineData("Unknown", "th", "en")]
        [InlineData("English", "th", "en")]
        public void AFileNamedWithTheCodeOfTheLanguageOrOneOfItsRegionsIsChosen(string system, string file, string chosen)
        {
            AddFile(file, "Test");
            Assert.Equal(chosen, Automatic(system));
        }

        [Fact]
        public void AFileWithItsOwnCodeWinsOverARegionalOneAndOverItsHeader()
        {
            AddFile("aa", "Português (Portuguese)");
            AddFile("pt-BR", "Português do Brasil");
            Assert.Equal("pt-BR", Automatic("Portuguese"));
            AddFile("pt", "Português");
            Assert.Equal("pt", Automatic("Portuguese"));
        }

        [Fact]
        public void ACopyOfTheTemplateThatStillSaysGermanIsNotTakenForGerman()
        {
            AddFile("xx", "(name of your language, for example Deutsch (German))");
            Assert.Equal("en", Automatic("German"));
            AddFile("de", "Deutsch (German)");
            Assert.Equal("de", Automatic("German"));
        }

        [Fact]
        public void StartingAgainForgetsAFakedComputerLanguage()
        {
            Loc.SystemLanguageOverride = () => "Thai";
            Loc.Init(null, "en");
            Assert.Null(Loc.SystemLanguageOverride);
        }
    }
}
