using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CWAccess.Game;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The game tells a mouse player to "press on the card-back" or "press and hold any card". The player hears the
    /// mod's keys instead (F, Enter, I...), in English, in Thai and in any language that has no line of its own for
    /// them; the screen keeps the game's text.
    /// </summary>
    public class KeyboardWordingTests : ModTest
    {
        private static readonly string GameTemplate = Path.Combine(Path.GetDirectoryName(TestPaths.Managed), "..", "CWAccess", "Languages", "game", "template.txt");

        private static readonly string ThaiGame = Path.Combine(TestPaths.ModSource, "Languages", "game", "th.txt");

        /// <summary>Needs the game's whole text table, which the mod writes where the game ran with it; skipped (with the reason) elsewhere.</summary>
        private sealed class GameTextsFactAttribute : FactAttribute
        {
            public GameTextsFactAttribute()
            {
                if (!File.Exists(GameTemplate)) Skip = "Needs " + GameTemplate + ": start the game once with the mod (or use the gametemplate debug command).";
            }
        }

        private const string PickerKey = "EquipmentSelect_SelectItemText";
        private const string PickerShown = "Select item.\\nPress and hold any card to expand it and view it.";
        private const string PassageKey = "Announcement_DefaultTextSecretPassage";
        private const string Passage = "You are in a secret passage. Press the button to bypass or press on the card itself to select it.\\n\\nHouse Card Info\\nCurrent Deck: %deckNumber\\nCurrent Card: %cardCurrent/%cardTotal";

        private static string AsSpoken(string shown)
        {
            return TextUtil.CleanRaw(TextUtil.Clean(shown));
        }

        [Fact]
        public void InEnglishTheMouseInstructionsAreSaidWithTheModsKeysAndTheScreenKeepsTheGames()
        {
            FakeGame.Texts(PickerKey, PickerShown);
            const string keys = "Select item. Press Enter on a card to choose it, or I to hear everything printed on it.";
            Assert.Equal(keys, AsSpoken(PickerShown));
            Assert.Equal(keys, G.Text(PickerKey));
            Assert.Equal("Select item. Press and hold any card to expand it and view it.", G.ScreenText(PickerKey));
            // Texts that are no mouse instruction are said as they are.
            Assert.Equal("Select item.", AsSpoken("Select item."));
        }

        [Fact]
        public void AMouseInstructionWithFilledInPartsKeepsThem()
        {
            FakeGame.Texts(PassageKey, Passage);
            string shown = Passage.Replace("%deckNumber", "One").Replace("%cardCurrent", "3").Replace("%cardTotal", "54");
            Assert.Equal("You are in a secret passage. Choose Bypass Card to skip the card, or press F to turn it over. House Card Info Current Deck: One Current Card: 3/54", AsSpoken(shown));
        }

        [Fact]
        public void ScreenTextsOutsideTheGamesTableAreWordedForTheKeysToo()
        {
            Assert.Equal("Endurance tracks how much damage you can take from poison and radiation. W says the maximum damage you can take.",
                AsSpoken("Endurance tracks how much damage you can take from poison and radiation. The maximum damage you can take is displayed in the bottom right of the screen."));
        }

        [Fact]
        public void ThaiSpeaksItsOwnKeyboardWording()
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                Directory.CreateDirectory(Path.Combine(dir, "Languages", "game"));
                File.Copy(TestPaths.Thai, Path.Combine(dir, "Languages", "th.txt"));
                File.Copy(ThaiGame, Path.Combine(dir, "Languages", "game", "th.txt"));
                FakeGame.Texts(PickerKey, PickerShown);
                Loc.Init(dir, "th");
                Assert.Equal("เลือกไอเท็ม กด Enter บนการ์ดเพื่อเลือก หรือกด I เพื่อฟังข้อความทั้งหมดบนการ์ด", AsSpoken(PickerShown));
                Assert.Equal("Select item. Press and hold any card to expand it and view it.", G.ScreenText(PickerKey));
            }
            finally
            {
                Loc.Init(null, "en");
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void ALanguageWithoutTheseLinesSaysTheEnglishKeyboardWordingAndOneWithThemItsOwn()
        {
            FakeGame.Texts(PickerKey, PickerShown, "FrontEnd_NewGame", "New Game");
            GameText.Load(LanguageFile.Parse("[keys]\nFrontEnd_NewGame = Neues Spiel\n"));
            Assert.Equal("Select item. Press Enter on a card to choose it, or I to hear everything printed on it.", AsSpoken(PickerShown));
            Assert.Equal("Neues Spiel", AsSpoken("New Game"));
            GameText.Load(LanguageFile.Parse("[keys]\n" + PickerKey + " = Gegenstand wählen.\\nEnter wählt die Karte.\n"));
            Assert.Equal("Gegenstand wählen. Enter wählt die Karte.", AsSpoken(PickerShown));
        }

        [Fact]
        public void TheKeyboardWordingTellsOfNoMouseOrPlaceOnScreen()
        {
            foreach (string line in GameText.KeyboardKeys.Values.Concat(GameText.KeyboardTexts.Values))
            {
                foreach (string mouse in new[] { "hold", "click", "top-left", "bottom", "right hand", "on the right", "the button", "card-back", "icon" })
                {
                    Assert.True(line.IndexOf(mouse, StringComparison.OrdinalIgnoreCase) < 0, "\"" + mouse + "\" in: " + line);
                }
            }
        }

        /// <summary>
        /// The game tells the player to "Choose Next", but the mod speaks that choice by its own name (choice_AT_*):
        /// the wording names the choice as it is said, in English and in Thai.
        /// </summary>
        [Theory]
        [InlineData("Announcement_CombatAutoWin", "choice_AT_AutoMelee")]
        [InlineData("Announcement_ShootAutoLose", "choice_AT_AutoMarksman")]
        [InlineData("Announcement_ShootAutoWin", "choice_AT_AutoMarksman")]
        public void AnInstructionNamesTheChoiceAsTheModSaysIt(string key, string choice)
        {
            Assert.Contains("Choose " + Loc.Get(choice) + " to", GameText.KeyboardKeys[key]);
            foreach (string line in GameText.KeyboardKeys.Values) Assert.DoesNotContain("Choose Next", line);
            LanguageFile th = LanguageFile.Parse(File.ReadAllText(ThaiGame, Encoding.UTF8));
            LanguageFile thMod = LanguageFile.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(ThaiGame)), "th.txt"), Encoding.UTF8));
            string thaiChoice = thMod.Sections.Values.Select(s => s.TryGetValue(choice, out string v) ? v : null).First(v => v != null);
            Assert.Contains("เลือก " + thaiChoice + " เพื่อ", th.Sections["keys"][key]);
            Assert.DoesNotContain("ถัดไป", th.Sections["keys"][key]);
        }

        [Fact]
        public void TheThaiFileHasItsOwnKeyboardWordingForEachOfThem()
        {
            LanguageFile th = LanguageFile.Parse(File.ReadAllText(ThaiGame, Encoding.UTF8));
            var problems = new List<string>();
            foreach (KeyValuePair<string, string> kv in GameText.KeyboardKeys)
            {
                if (!th.Sections["keys"].TryGetValue(kv.Key, out string thai)) problems.Add("missing " + kv.Key);
                else if (!GameText.SameWords(kv.Value, thai)) problems.Add("%words differ: " + kv.Key);
            }
            foreach (string shown in GameText.KeyboardTexts.Keys) if (!th.Sections["texts"].ContainsKey(shown)) problems.Add("missing text " + shown);
            // Thai for "press and hold", "click", "top left", "bottom right", "bottom of the screen", "on the right", "press the button".
            var mouse = new[] { "กดค้าง", "คลิก", "มุมซ้ายบน", "มุมขวาล่าง", "ด้านล่างของหน้าจอ", "ด้านขวา", "กดปุ่ม", "กดที่หลังการ์ด" };
            IEnumerable<string> thaiLines = GameText.KeyboardKeys.Keys.Where(k => th.Sections["keys"].ContainsKey(k)).Select(k => th.Sections["keys"][k])
                .Concat(GameText.KeyboardTexts.Keys.Where(t => th.Sections["texts"].ContainsKey(t)).Select(t => th.Sections["texts"][t]));
            foreach (string line in thaiLines)
            {
                foreach (string word in mouse) if (line.Contains(word)) problems.Add("\"" + word + "\" in: " + line);
            }
            Assert.True(problems.Count == 0, string.Join("; ", problems));
        }

        [Fact]
        public void TheGameTextTemplateOffersTheKeyboardWordingForTranslation()
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                FakeGame.Texts(PickerKey, PickerShown, "FrontEnd_NewGame", "New Game");
                LanguageFile f = LanguageFile.Parse(File.ReadAllText(GameText.WriteTemplate(dir), Encoding.UTF8));
                Assert.Equal(GameText.KeyboardKeys[PickerKey], f.Sections["keys"][PickerKey]);
                Assert.Equal("New Game", f.Sections["keys"]["FrontEnd_NewGame"]);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>Each keyboard line belongs to a text of the game and keeps its %words (the game fills them in).</summary>
        [GameTextsFact]
        public void EveryKeyboardLineBelongsToATextOfTheGame()
        {
            LanguageFile template = LanguageFile.Parse(File.ReadAllText(GameTemplate, Encoding.UTF8));
            var problems = new List<string>();
            foreach (KeyValuePair<string, string> kv in GameText.KeyboardKeys)
            {
                if (!template.Sections["keys"].TryGetValue(kv.Key, out string english)) problems.Add("not a key of the game: " + kv.Key);
                else if (!GameText.SameWords(english, kv.Value)) problems.Add("%words differ: " + kv.Key);
            }
            foreach (string shown in GameText.KeyboardTexts.Keys) if (!template.Sections["texts"].ContainsKey(shown)) problems.Add("not a text of the game: " + shown);
            Assert.True(problems.Count == 0, string.Join("; ", problems));
        }
    }
}
