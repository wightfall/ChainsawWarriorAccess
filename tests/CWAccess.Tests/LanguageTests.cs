using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>The format of every language file (the mod's, the setup's, the game's texts), as translators write it.</summary>
    public class LanguageFileTests
    {
        [Fact]
        public void ParsesHeaderSectionsAndLineBreaks()
        {
            LanguageFile f = LanguageFile.Parse("# Language: ไทย (Thai)\n# a comment\nhello = สวัสดี\nmulti = a\\nb\n[setup]\nbtn = ปุ่ม\n");
            Assert.Equal("ไทย (Thai)", f.Name);
            Assert.Equal("สวัสดี", f.Entries["hello"]);
            Assert.Equal("a\nb", f.Entries["multi"]);
            Assert.False(f.Entries.ContainsKey("btn"));
            Assert.Equal("ปุ่ม", f.Sections["setup"]["btn"]);
        }

        [Fact]
        public void OnlyTheFirstEqualsSignSplits()
        {
            LanguageFile f = LanguageFile.Parse("key = a = b");
            Assert.Equal("a = b", f.Entries["key"]);
        }

        /// <summary>A file saved by Notepad starts with a byte order mark: its first line still counts.</summary>
        [Theory]
        [InlineData("﻿# Language: Deutsch\nstate_on = an")]
        [InlineData("﻿  # Language: Deutsch\r\nstate_on = an\r\n")]
        public void AByteOrderMarkIsIgnored(string text)
        {
            LanguageFile f = LanguageFile.Parse(text);
            Assert.Equal("Deutsch", f.Name);
            Assert.Equal("an", f.Entries["state_on"]);
            Assert.Single(f.Entries);
        }

        [Fact]
        public void AByteOrderMarkBeforeTheFirstKeyIsNotPartOfIt()
        {
            LanguageFile f = LanguageFile.Parse("﻿state_on = an");
            Assert.Equal("an", f.Entries["state_on"]);
        }

        /// <summary>Sections hold their own keys (the setup's texts); a section named again goes on where it was.</summary>
        [Fact]
        public void SectionsKeepTheirKeysApart()
        {
            LanguageFile f = LanguageFile.Parse("top = 1\n[setup]\nbtn = a\n[ Keys ]\nk = b\n[SETUP]\nbtn2 = c\n");
            Assert.Equal(new[] { "top" }, f.Entries.Keys.ToArray());
            Assert.Equal("1", f.Sections[""]["top"]);
            Assert.Equal(new[] { "btn", "btn2" }, f.Sections["setup"].Keys.ToArray());
            Assert.Equal("b", f.Sections["keys"]["k"]);
        }

        /// <summary>Comment lines are skipped wherever they are; a # inside a text is part of the text.</summary>
        [Fact]
        public void CommentsAreSkippedButAHashInATextStays()
        {
            LanguageFile f = LanguageFile.Parse("# a comment = not a key\n   # indented comment\n##### Group\nkey = Press # to start\n");
            Assert.Equal("Press # to start", f.Entries["key"]);
            Assert.Single(f.Entries);
            Assert.Equal(string.Empty, f.Name);
        }

        [Fact]
        public void EqualsSignsInsideTheTextAndSpacesAroundAreHandled()
        {
            LanguageFile f = LanguageFile.Parse("a=b=c\n  spaced key   =   x = y  \nempty =\n");
            Assert.Equal("b=c", f.Entries["a"]);
            Assert.Equal("x = y", f.Entries["spaced key"]);
            // An empty text is kept as empty: the mod then speaks English.
            Assert.Equal(string.Empty, f.Entries["empty"]);
        }

        /// <summary>Lines that are not "key = text" (stray words, leftovers of a merge) are skipped; the rest still loads.</summary>
        [Fact]
        public void OddAndLeftoverLinesAreSkipped()
        {
            LanguageFile f = LanguageFile.Parse("<<<<<<< HEAD\none = 1\n=======\n= no key\njust words\n>>>>>>> branch\ntwo = 2\n[unclosed\nthree = 3");
            Assert.Equal(new[] { "one", "two", "three" }, f.Entries.Keys.ToArray());
            Assert.Equal("3", f.Entries["three"]);
        }

        /// <summary>A key written twice: the later line wins, in its section and among the mod's texts.</summary>
        [Fact]
        public void TheLastOfTwiceWrittenKeysWins()
        {
            LanguageFile f = LanguageFile.Parse("key = first\nkey = second\n[setup]\nb = one\nb = two\n");
            Assert.Equal("second", f.Entries["key"]);
            Assert.Equal("second", f.Sections[""]["key"]);
            Assert.Equal("two", f.Sections["setup"]["b"]);
        }

        [Fact]
        public void KeysAreCaseSensitiveAndLineEndingsOfAnyKindWork()
        {
            LanguageFile f = LanguageFile.Parse("Key = upper\rkey = lower\r\nKEY = all\n");
            Assert.Equal(3, f.Entries.Count);
            Assert.Equal("lower", f.Entries["key"]);
        }

        [Fact]
        public void NothingToParseIsAnEmptyFile()
        {
            Assert.Empty(LanguageFile.Parse(null).Entries);
            Assert.Empty(LanguageFile.Parse("").Entries);
            Assert.Equal(new[] { "" }, LanguageFile.Parse(null).Sections.Keys.ToArray());
        }

        /// <summary>The file's name is its code; without a "# Language:" line it is also its name.</summary>
        [Fact]
        public void LoadTakesTheCodeFromTheFileName()
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                string path = Path.Combine(dir, "de.txt");
                File.WriteAllText(path, "state_on = an\n", new UTF8Encoding(true));
                LanguageFile f = LanguageFile.Load(path);
                Assert.Equal("de", f.Code);
                Assert.Equal("de", f.Name);
                Assert.Equal("an", f.Entries["state_on"]);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>The template written for translators reads back as the same texts, line breaks included.</summary>
        [Fact]
        public void ATemplateReadsBackAsTheSameTexts()
        {
            var english = new[] { new KeyValuePair<string, string>("a", "one\ntwo"), new KeyValuePair<string, string>("b", "x = y") };
            LanguageFile f = LanguageFile.Parse(LanguageFile.Template(english, "# Language: English\r\n"));
            Assert.Equal("English", f.Name);
            Assert.Equal("one\ntwo", f.Entries["a"]);
            Assert.Equal("x = y", f.Entries["b"]);
        }

        [Fact]
        public void GroupsAreWrittenInTheGivenOrderUnknownOnesLast()
        {
            var sb = new StringBuilder();
            var entries = new[] { new KeyValuePair<string, string>("z_1", "Z"), new KeyValuePair<string, string>("a_1", "A"), new KeyValuePair<string, string>("q_1", "Q"), new KeyValuePair<string, string>("a_2", "A2") };
            LanguageFile.AppendGrouped(sb, entries, k => k.Substring(0, 1), new[] { "a", "z" });
            Assert.Equal("\r\n##### a\r\na_1 = A\r\na_2 = A2\r\n\r\n##### z\r\nz_1 = Z\r\n\r\n##### q\r\nq_1 = Q\r\n", sb.ToString());
        }

        [Theory]
        [InlineData("{0} of {1}", "{1} จาก {0}", true)]
        [InlineData("{0} of {1}", "{0} จาก", false)]
        [InlineData("no braces", "ไม่มี", true)]
        [InlineData("{0}", "{0} {0}", true)]
        [InlineData("{0}", "", false)]
        [InlineData("", null, true)]
        [InlineData("{0} {10}", "{10} {0}", true)]
        [InlineData("{0} {1}", "{0} {01}", true)]
        [InlineData("{0}", "{99999999999}", false)]
        [InlineData("{0}", "{0} {99999999999}", false)]
        [InlineData("no braces", "{99999999999}", false)]
        [InlineData("{99999999999}", "{99999999999}", false)]
        [InlineData("{0}", "{๐}", false)]
        [InlineData("{2147483647}", "{2147483647}", true)]
        public void PlaceholdersMustMatch(string english, string translated, bool expected)
        {
            Assert.Equal(expected, LanguageFile.PlaceholdersMatch(english, translated));
        }

        /// <summary>
        /// A line with a placeholder number too big to read is said in English; the rest of the language still loads
        /// (before, reading the number failed and the whole language was lost).
        /// </summary>
        [Fact]
        public void AnUnreadablePlaceholderLosesOnlyItsOwnLine()
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                Directory.CreateDirectory(Path.Combine(dir, "Languages"));
                File.WriteAllText(Path.Combine(dir, "Languages", "xx.txt"), "# Language: Test\nstate_on = AN\nstat_wounds = {99999999999} {1}\nedge_top = {๐} oben\n", Encoding.UTF8);
                Loc.Init(dir, "xx");
                Assert.Equal("xx", Loc.Code);
                Assert.Equal("AN", Loc.Get("state_on"));
                Assert.Equal("Wounds 3 of 10", Loc.Get("stat_wounds", 3, 10));
                Assert.Equal("Top.", Loc.Get("edge_top"));
            }
            finally
            {
                Loc.Use("en");
                Directory.Delete(dir, true);
            }
        }
    }

    public class ThaiTranslationTests
    {
        private static LanguageFile Thai => LanguageFile.Parse(File.ReadAllText(TestPaths.Thai, Encoding.UTF8));

        [Fact]
        public void EveryModTextIsTranslated()
        {
            LanguageFile th = Thai;
            List<string> missing = Loc.All.Select(kv => kv.Key).Where(k => !th.Entries.ContainsKey(k) || th.Entries[k].Length == 0).ToList();
            Assert.True(missing.Count == 0, "Missing Thai texts: " + string.Join(", ", missing));
        }

        [Fact]
        public void NoStaleThaiTexts()
        {
            var english = new HashSet<string>(Loc.All.Select(kv => kv.Key));
            List<string> stale = Thai.Entries.Keys.Where(k => !english.Contains(k)).ToList();
            Assert.True(stale.Count == 0, "Thai texts without an English text: " + string.Join(", ", stale));
        }

        [Fact]
        public void ThaiPlaceholdersMatchEnglish()
        {
            LanguageFile th = Thai;
            List<string> bad = Loc.All.Where(kv => th.Entries.ContainsKey(kv.Key) && !LanguageFile.PlaceholdersMatch(kv.Value, th.Entries[kv.Key])).Select(kv => kv.Key).ToList();
            Assert.True(bad.Count == 0, "Placeholders differ: " + string.Join(", ", bad));
        }

        [Fact]
        public void HelpTextsKeepTheirLineCount()
        {
            LanguageFile th = Thai;
            foreach (KeyValuePair<string, string> kv in Loc.All.Where(kv => kv.Key.StartsWith("help_")))
            {
                Assert.Equal(kv.Value.Split('\n').Length, th.Entries[kv.Key].Split('\n').Length);
            }
        }

        [Fact]
        public void EverySetupTextIsTranslated()
        {
            Dictionary<string, string> setup = Thai.Sections["setup"];
            var keys = new Dictionary<string, string>();
            foreach (string path in Directory.GetFiles(TestPaths.InstallerSource, "*.cs"))
            {
                foreach (Match m in Regex.Matches(File.ReadAllText(path), "SetupText\\.[TF]\\(\"([a-z_]+)\",\\s*\"((?:[^\"\\\\]|\\\\.)*)\"")) keys[m.Groups[1].Value] = m.Groups[2].Value;
            }
            Assert.NotEmpty(keys);
            List<string> missing = keys.Keys.Where(k => !setup.ContainsKey(k)).ToList();
            Assert.True(missing.Count == 0, "Missing Thai setup texts: " + string.Join(", ", missing));
            List<string> bad = keys.Where(kv => setup.ContainsKey(kv.Key) && !LanguageFile.PlaceholdersMatch(kv.Value, setup[kv.Key])).Select(kv => kv.Key).ToList();
            Assert.True(bad.Count == 0, "Setup placeholders differ: " + string.Join(", ", bad));
        }
    }

    public class LocTests
    {
        [Fact]
        public void EveryTextKeyUsedInTheCodeExists()
        {
            var english = new HashSet<string>(Loc.All.Select(kv => kv.Key));
            var missing = new SortedSet<string>();
            foreach (string path in Directory.GetFiles(TestPaths.ModSource, "*.cs", SearchOption.AllDirectories))
            {
                if (path.Contains("\\obj\\") || path.Contains("\\bin\\")) continue;
                foreach (Match m in Regex.Matches(File.ReadAllText(path), "Loc\\.(?:Get|Role)\\(\"([A-Za-z0-9_]+)\"[,)]"))
                {
                    if (!english.Contains(m.Groups[1].Value)) missing.Add(m.Groups[1].Value + " (" + Path.GetFileName(path) + ")");
                }
            }
            Assert.True(missing.Count == 0, "Text keys used but not defined: " + string.Join(", ", missing));
        }

        [Fact]
        public void EnglishFormatsAreValid()
        {
            foreach (KeyValuePair<string, string> kv in Loc.All)
            {
                string s = string.Format(kv.Value, "a", "b", "c", "d", "e");
                Assert.NotNull(s);
            }
        }

        [Fact]
        public void LanguageFileSwitchesAndFallsBack()
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                Directory.CreateDirectory(Path.Combine(dir, "Languages"));
                File.WriteAllText(Path.Combine(dir, "Languages", "xx.txt"), "# Language: Test\nstate_on = ON!\nedge_top = {9} broken\n", Encoding.UTF8);
                Loc.Init(dir, "xx");
                Assert.Equal("xx", Loc.Code);
                Assert.Equal("ON!", Loc.Get("state_on"));
                // A translation with wrong placeholders is ignored.
                Assert.Equal("Top.", Loc.Get("edge_top"));
                // Not translated: English.
                Assert.Equal("off", Loc.Get("state_off"));
                Loc.Use("en");
                Assert.Equal("on", Loc.Get("state_on"));
                Assert.Contains(Loc.Available(), c => c.Code == "xx" && c.Name == "Test");
            }
            finally
            {
                Loc.Use("en");
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void ThaiLoadsInTheMod()
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                Directory.CreateDirectory(Path.Combine(dir, "Languages"));
                File.Copy(TestPaths.Thai, Path.Combine(dir, "Languages", "th.txt"));
                Loc.Init(dir, "th");
                Assert.Equal("เปิด", Loc.Get("state_on"));
                Assert.Equal("บาดแผล 3 จาก 10", Loc.Get("stat_wounds", 3, 10));
            }
            finally
            {
                Loc.Use("en");
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void MissingKeyReturnsTheKey()
        {
            Assert.Equal("no_such_key 5", Loc.Get("no_such_key", 5));
        }

        /// <summary>
        /// A Language setting typed into CWAccess.ini that cannot name a file (a colon, a folder, a character Windows
        /// refuses) used to stop the mod at start. Now the mod speaks English, watches no file for it, and the log
        /// says why.
        /// </summary>
        [Theory]
        [InlineData("th:")]
        [InlineData("C:th")]
        [InlineData("..\\..\\th")]
        [InlineData("../th")]
        [InlineData("..")]
        [InlineData("t\"h")]
        [InlineData("<th>")]
        [InlineData("t|h")]
        [InlineData("th?")]
        [InlineData("th*")]
        [InlineData("t\th")]
        [InlineData("th\u0001")]
        public void ALanguageSettingThatCannotBeAFileNameFallsBackToEnglish(string setting)
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                Directory.CreateDirectory(Path.Combine(dir, "Languages"));
                File.Copy(TestPaths.Thai, Path.Combine(dir, "Languages", "th.txt"));
                Log.Init(dir);
                Loc.Init(dir, setting);
                Assert.Equal("en", Loc.Code);
                Assert.Equal("on", Loc.Get("state_on"));
                Assert.Equal("en", Loc.Resolve(setting));
                Assert.Contains(LogTests.ReadLines(Log.Path), l => l.Contains("[Warn] Language setting cannot be the name of a language file, English is used: "));
            }
            finally
            {
                Log.ResetForTests();
                Loc.Use("en");
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// The warning ends with the setting once, as it was typed: quotes typed around it ("th") are not doubled by
        /// quotes of the log's own, which a screen reader would read as two pairs. Control characters show as \uXXXX.
        /// </summary>
        [Theory]
        [InlineData("\"th\"", "\"th\"")]
        [InlineData("th:", "th:")]
        [InlineData("..\\th", "..\\th")]
        [InlineData("t\th", "t\\u0009h")]
        public void TheWarningShowsTheSettingOnceAsTyped(string setting, string shown)
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                Log.Init(dir);
                Loc.Init(dir, setting);
                string warning = LogTests.ReadLines(Log.Path).Single(l => l.Contains("[Warn] Language setting"));
                Assert.EndsWith("[Warn] Language setting cannot be the name of a language file, English is used: " + shown, warning);
                Assert.DoesNotContain("\"\"", warning);
            }
            finally
            {
                Log.ResetForTests();
                Loc.Use("en");
                Directory.Delete(dir, true);
            }
        }

        /// <summary>Codes that are file names still work, spaces around them included.</summary>
        [Theory]
        [InlineData("th", true)]
        [InlineData("pt-BR", true)]
        [InlineData("zh_Hans", true)]
        [InlineData("my language", true)]
        [InlineData("", false)]
        [InlineData(".", false)]
        [InlineData("th/x", false)]
        [InlineData("th\\x", false)]
        public void OnlyCodesThatCanBeFileNamesAreUsed(string code, bool usable)
        {
            Assert.Equal(usable, Loc.IsFileCode(code));
        }

        [Fact]
        public void SpacesAroundAUsableCodeAreIgnored()
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                Directory.CreateDirectory(Path.Combine(dir, "Languages"));
                File.Copy(TestPaths.Thai, Path.Combine(dir, "Languages", "th.txt"));
                Loc.Init(dir, "  th ");
                Assert.Equal("th", Loc.Code);
            }
            finally
            {
                Loc.Use("en");
                Directory.Delete(dir, true);
            }
        }
    }

    /// <summary>How the game's texts are made ready for speech: colour codes and line breaks out, parts joined into sentences.</summary>
    public class TextUtilTests : ModTest
    {
        [Theory]
        [InlineData("[ff0000]Red[-] text", "Red text")]
        [InlineData("Line\none\\nand  two", "Line one and two")]
        [InlineData("  ", "")]
        [InlineData(null, "")]
        [InlineData("[FF00aa]Mixed case[-] and [-]closing", "Mixed case and closing")]
        [InlineData("[ff0000][-]", "")]
        [InlineData("tab\there\r\nand\rthere", "tab here and there")]
        [InlineData("\\n\\nLeading breaks\\n", "Leading breaks")]
        [InlineData("[b]not a colour[/b] [ff00]short[1234567]", "[b]not a colour[/b] [ff00]short[1234567]")]
        [InlineData("  Ten  Points ", "Ten Points")]
        public void CleanRawRemovesCodesAndBreaks(string raw, string expected)
        {
            Assert.Equal(expected, TextUtil.CleanRaw(raw));
        }

        /// <summary>Without a translation in use, Clean is CleanRaw: the game's English as it is on screen.</summary>
        [Theory]
        [InlineData("[ff0000]Zombie[-]\\nattacks", "Zombie attacks")]
        [InlineData(null, "")]
        [InlineData("   ", "")]
        public void CleanWithoutATranslationIsTheTextOnScreen(string raw, string expected)
        {
            Assert.Equal(expected, TextUtil.Clean(raw));
        }

        [Theory]
        [InlineData("Button_NewGame", "New Game")]
        [InlineData("Button_Save_01", "Save 01")]
        [InlineData("Text_Credits_1", "Credits 1")]
        [InlineData("Btn_Back", "Back")]
        [InlineData("Toggle_Music", "Music")]
        [InlineData("Button_Text_Score", "Score")]
        [InlineData("HouseCard(Clone)", "House Card")]
        [InlineData("Button_Card (Clone)(Clone)", "Card")]
        [InlineData("__Odd__Name__", "Odd Name")]
        [InlineData("Button_", "")]
        [InlineData("ButtonNewGame", "Button New Game")]
        [InlineData(null, "")]
        [InlineData("", "")]
        public void ObjectNamesBecomeWords(string name, string expected)
        {
            Assert.Equal(expected, TextUtil.FromObjectName(name));
        }

        [Fact]
        public void JoinAddsFullStopsOnlyWhereNeeded()
        {
            Assert.Equal("Hello. World! Again", TextUtil.Join("Hello", "World!", "", null, "Again"));
        }

        /// <summary>A part that ends in its own punctuation gets no full stop; one that cleans to nothing is left out.</summary>
        [Fact]
        public void JoinKeepsThePunctuationOfEachPart()
        {
            Assert.Equal("Why? Because: yes, no. Done... End", TextUtil.Join("Why?", "Because:", "yes,", "no.", "Done...", "End"));
            Assert.Equal("A. B", TextUtil.Join("  A  ", "[ff0000][-]", "\\n", "B"));
        }

        [Fact]
        public void JoinOfNothingIsEmpty()
        {
            Assert.Equal(string.Empty, TextUtil.Join());
            Assert.Equal(string.Empty, TextUtil.Join(null, "", "  "));
            Assert.Equal(string.Empty, TextUtil.Join(new List<string>()));
        }

        /// <summary>Each part is cleaned (colour codes, line breaks) before it is joined.</summary>
        [Fact]
        public void JoinCleansEachPart()
        {
            Assert.Equal("Wounds 3. Endurance 2", TextUtil.Join(new List<string> { "[ff0000]Wounds 3[-]", "Endurance\\n2" }));
        }
    }
}
