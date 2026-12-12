using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// A line of a translation or of the player's strings.txt with a stray { or } never breaks speech: that line is said
    /// in English, and CWAccess.log names it once, with its file, so the translator can find it.
    /// </summary>
    public class StrayBraceTests : ModTest
    {
        private readonly string dir = TestPaths.NewTempDir();

        public override void Dispose()
        {
            base.Dispose();
            Directory.Delete(dir, true);
        }

        private string Translation(string lines)
        {
            Directory.CreateDirectory(Path.Combine(dir, "Languages"));
            string path = Path.Combine(dir, "Languages", "xx.txt");
            File.WriteAllText(path, "# Language: Test\nstate_on = AN\n" + lines + "\n", Encoding.UTF8);
            Loc.Init(dir, "xx");
            return path;
        }

        [Theory]
        [InlineData("Blessures {0} sur {1")]
        [InlineData("Blessures {0} sur 1}")]
        [InlineData("Blessures {0 sur {1}")]
        [InlineData("Blessures {{0} sur {1}")]
        [InlineData("Blessures {0} sur {1}}")]
        [InlineData("Blessures {} {0} sur {1}")]
        [InlineData("Blessures {x} {0} sur {1}")]
        [InlineData("Blessures {0} sur {1} {")]
        [InlineData("} Blessures {0} sur {1}")]
        [InlineData("Blessures {0:N} sur {1}")]
        public void ALineWithAStrayBraceIsSaidInEnglish(string translation)
        {
            string path = Translation("stat_wounds = " + translation);
            Assert.Equal("Wounds 3 of 9", Loc.Get("stat_wounds", 3, 9));
            Assert.Equal("AN", Loc.Get("state_on"));
            string skipped = Loc.Skipped.Single();
            Assert.Contains("stat_wounds", skipped);
            Assert.Contains(path, skipped);
        }

        [Theory]
        [InlineData("Blessures {0}")]
        [InlineData("Blessures {0} sur {1} {2}")]
        [InlineData("Blessures {1} sur {1}")]
        public void ATranslationThatFillsInOtherPartsThanTheEnglishIsSaidInEnglish(string translation)
        {
            Translation("stat_wounds = " + translation);
            Assert.Equal("Wounds 3 of 9", Loc.Get("stat_wounds", 3, 9));
            Assert.Contains("stat_wounds", Loc.Skipped.Single());
        }

        [Fact]
        public void BracesWrittenTwiceAreBracesAndKeepTheLine()
        {
            Translation("stat_wounds = Blessures {1}/{0} {{max}}");
            Assert.Equal("Blessures 9/3 {max}", Loc.Get("stat_wounds", 3, 9));
            Assert.Empty(Loc.Skipped);
        }

        /// <summary>The screens are read several times a second: a broken line must not fill the log.</summary>
        [Fact]
        public void TheSkippedLineIsLoggedOnceNotEachTimeItIsSaid()
        {
            Translation("stat_wounds = Blessures {0} sur {1");
            for (int i = 0; i < 10; i++) Loc.Get("stat_wounds", i, 9);
            Assert.Single(Loc.Skipped);
            // Saving the file again (live reload) reports the line again, once.
            Loc.Use("xx");
            Assert.Single(Loc.Skipped);
        }

        [Fact]
        public void TheStringsFileFollowsTheSameRulesButMayLeaveAPartOut()
        {
            string strings = Path.Combine(dir, "strings.txt");
            File.WriteAllText(strings, "stat_wounds = Wounds {0} only\nposition = {0} of {1\nstate_on = on {0}\n", Encoding.UTF8);
            Loc.Init(dir, "en");
            Assert.Equal("Wounds 3 only", Loc.Get("stat_wounds", 3, 9));
            Assert.Equal("1 of 10", Loc.Get("position", 1, 10));
            Assert.Equal("on", Loc.Get("state_on"));
            Assert.Equal(2, Loc.Skipped.Count);
            Assert.True(Loc.Skipped.All(s => s.Contains(strings)), string.Join("; ", Loc.Skipped));
        }

        /// <summary>A text that only goes wrong while it is filled in (one the mod has no English for) is still not thrown.</summary>
        [Fact]
        public void FillingInNeverThrows()
        {
            string strings = Path.Combine(dir, "strings.txt");
            File.WriteAllText(strings, "my_own_text = {0} and {1}\n", Encoding.UTF8);
            Loc.Init(dir, "en");
            Assert.Equal("my_own_text a", Loc.Get("my_own_text", "a"));
            Assert.Equal("my_own_text a", Loc.Get("my_own_text", "a"));
            Assert.Contains(strings, Loc.Skipped.Single());
        }

        [Fact]
        public void ControlsSaidWithoutTheirTypeFallBackToEnglishToo()
        {
            Translation("role_button_plain = {0");
            Settings.SpeakRoles.Value = false;
            Assert.Equal("OK", Loc.Role("role_button", "OK"));
            Settings.SpeakRoles.Value = true;
            Assert.Equal("OK, button", Loc.Role("role_button", "OK"));
        }

        [Theory]
        [InlineData("{0} of {1}", "0,1")]
        [InlineData("{1} {0} {1}", "0,1")]
        [InlineData("{{0}} and }}", "")]
        [InlineData("no braces", "")]
        [InlineData("{0", null)]
        [InlineData("x}", null)]
        [InlineData("{0,5}", null)]
        [InlineData("{-1}", null)]
        public void PlaceholdersAreReadTheWayTheyAreFilledIn(string text, string expected)
        {
            var found = Loc.Placeholders(text);
            Assert.Equal(expected, found == null ? null : string.Join(",", found.Select(n => n.ToString()).ToArray()));
        }
    }
}
