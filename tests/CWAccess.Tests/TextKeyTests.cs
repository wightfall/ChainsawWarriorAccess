using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CWAccess.Audio;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The mod's texts and the code agree: every text the code puts together from a prefix ("cue_" + the cue) exists,
    /// every text is said somewhere (translators do not translate dead lines), and the Thai lines name the same keys as
    /// the English ones, so a translation cannot silently drop "F1" or "Escape" from a help line.
    /// </summary>
    public class TextKeyTests
    {
        private static HashSet<string> English => new HashSet<string>(Loc.All.Select(kv => kv.Key));

        /// <summary>The screens the game registers (CUIManager.Initialise: AddScreen("Name", ...)).</summary>
        private static List<string> GameScreens()
        {
            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(TestPaths.Managed);
            using (ModuleDefinition game = ModuleDefinition.ReadModule(TestPaths.OriginalAssembly, new ReaderParameters { AssemblyResolver = resolver }))
            {
                var names = new List<string>();
                var strings = new List<string>();
                foreach (Instruction i in game.GetType("CUIManager").Methods.First(m => m.Name == "Initialise").Body.Instructions)
                {
                    if (i.Operand is string s) strings.Add(s);
                    // AddScreen(name, transform.FindChild(child).gameObject): the name is the string before the child's.
                    else if (i.Operand is MethodReference m && m.Name == "AddScreen" && strings.Count >= 2) names.Add(strings[strings.Count - 2]);
                }
                return names.Distinct().ToList();
            }
        }

        /// <summary>I on a choice, F1, the settings, cards and screens all look up texts by a prefix and a name.</summary>
        [Fact]
        public void EveryTextBuiltFromAPrefixExists()
        {
            var wanted = new List<string>();
            foreach (Cue c in Enum.GetValues(typeof(Cue)))
            {
                wanted.Add("cue_" + c);
                wanted.Add("cuedesc_" + c);
            }
            foreach (EActionType a in Enum.GetValues(typeof(EActionType)))
            {
                if (a != EActionType.AT_None && a != EActionType.AT_NumActions) wanted.Add("actionhelp_" + a);
            }
            foreach (EGameDifficulty d in Enum.GetValues(typeof(EGameDifficulty))) wanted.Add("difficulty_" + d);
            foreach (ESkillType s in Enum.GetValues(typeof(ESkillType))) wanted.Add("skill_" + s);
            // The kinds of equipment (the shop's tabs), the sections of Shift+F1, the comic's scenes, the speech choices.
            foreach (string code in new[] { "C", "D", "G", "H", "W", "S" }) wanted.Add("category_" + code);
            foreach (string s in new[] { "global", "menu", "board", "cards", "panel", "settings" })
            {
                wanted.Add("keys_section_" + s);
                wanted.Add("help_" + s);
            }
            wanted.Add("keys_section_cues");
            for (int i = 1; i <= 5; i++) wanted.Add("comic_scene_" + i);
            foreach (string v in new[] { "auto", "helper" }) wanted.Add("set_speech_" + v);
            foreach (string r in new[] { "role_button", "role_checkbox", "role_radio", "role_slider", "role_number" }) wanted.Add(r + "_plain");
            // The game's house cards (decompiled card data): rooms on the backs, kinds of enemy, cards that have no name.
            foreach (string back in new[] { "Corridor", "Stairs", "Room", "Balcony", "Elevator", "Wandering Zombie" }) wanted.Add("room_" + back);
            foreach (string t in new[] { "Zombie", "ChaosAgent", "Door", "MeatMachine", "Mutant", "RatPack" })
            {
                wanted.Add("type_" + t);
                wanted.Add("hits_" + t);
            }
            foreach (string t in new[] { "ContaminatedRatPack", "Darkness", "Slime" }) wanted.Add("type_" + t);
            foreach (string c in new[] { "Empty", "Clear", "FirstAid", "Dump", "Secret" }) wanted.Add("card_class_" + c);
            // Every screen of the game has a title; the game board has its own.
            List<string> screens = GameScreens();
            Assert.Contains("MainMenu", screens);
            foreach (string screen in screens) wanted.Add(screen == "Game" ? "screen_board" : "screen_" + screen);
            wanted.Add("screen_Confirm");
            // Not wanted: "action_" + a choice (a choice keeps the game's own name unless a file renames it) and
            // "obj_" + a button (only buttons without a caption have one).
            HashSet<string> english = English;
            List<string> missing = wanted.Distinct().Where(k => !english.Contains(k)).ToList();
            Assert.True(missing.Count == 0, "Texts the code asks for but Loc.cs does not have: " + string.Join(", ", missing));
        }

        /// <summary>
        /// Texts no code uses. Known exceptions, for the coordinator to settle after merging (each says why); keep this
        /// list empty when possible.
        /// </summary>
        private static readonly string[] UnusedKnown =
        {
        };

        /// <summary>The string literals of the mod's code, without Loc's own list of texts and its grouping prefixes.</summary>
        private static HashSet<string> CodeStrings()
        {
            var found = new HashSet<string>(StringComparer.Ordinal);
            foreach (string path in Directory.GetFiles(TestPaths.ModSource, "*.cs", SearchOption.AllDirectories))
            {
                if (path.Contains("\\obj\\") || path.Contains("\\bin\\")) continue;
                string src = File.ReadAllText(path);
                if (Path.GetFileName(path) == "Loc.cs")
                {
                    src = Regex.Replace(src, @"Dictionary<string, string> texts = new Dictionary<string, string>\s*\{.*?\n\s*\};", string.Empty, RegexOptions.Singleline);
                    src = Regex.Replace(src, @"CategoryPrefixes =\s*\{.*?\n\s*\};", string.Empty, RegexOptions.Singleline);
                }
                src = Regex.Replace(src, @"'(?:[^'\\]|\\.)'", "' '");
                foreach (Match m in Regex.Matches(src, "\"((?:[^\"\\\\]|\\\\.)*)\"")) found.Add(m.Groups[1].Value);
            }
            return found;
        }

        /// <summary>
        /// A text counts as used when the code has it as a string, or a family prefix of it ("cue_"), or builds it from two
        /// strings: a key and a suffix ("role_button" + "_plain") or a key, "_" and a value ("set_speech", "auto").
        /// </summary>
        [Fact]
        public void EveryTextIsUsedByTheCode()
        {
            HashSet<string> code = CodeStrings();
            // Loc's own list of texts is not counted (else every text would be "used"); the code's strings are.
            Assert.DoesNotContain("cuedesc_Night", code);
            Assert.Contains("cuedesc_", code);
            List<string> prefixes = code.Where(s => s.Length >= 3 && s.EndsWith("_") && !s.StartsWith("_") && Regex.IsMatch(s, "^[A-Za-z][A-Za-z0-9_]*$")).ToList();
            var unused = new List<string>();
            foreach (string key in English)
            {
                if (code.Contains(key) || prefixes.Any(p => key.StartsWith(p, StringComparison.Ordinal))) continue;
                bool built = false;
                for (int i = key.IndexOf('_'); i > 0 && !built; i = key.IndexOf('_', i + 1))
                {
                    string head = key.Substring(0, i);
                    built = code.Contains(head) && (code.Contains(key.Substring(i)) || code.Contains(key.Substring(i + 1)));
                }
                if (!built) unused.Add(key);
            }
            List<string> news = unused.Except(UnusedKnown).OrderBy(k => k, StringComparer.Ordinal).ToList();
            Assert.True(news.Count == 0, "Texts no code uses (remove them, or add them to UnusedKnown with the reason): " + string.Join(", ", news));
            List<string> stale = UnusedKnown.Except(unused).ToList();
            Assert.True(stale.Count == 0, "Used again, remove from UnusedKnown: " + string.Join(", ", stale));
        }

        // Key names as the English texts write them; "Spacebar" and "Ctrl" are the same keys as "Space" and "Control".
        private static readonly Regex KeyName = new Regex(@"(?<![A-Za-z0-9])(F(?:1[0-2]|[1-9])|Enter|Spacebar|Space|Escape|Backspace|Tab|Shift|Ctrl|Control|Home|End|Page Up|Page Down)(?![A-Za-z0-9])");

        // A letter key before its colon: "I: details", "E: list your equipment; Shift+E: open ...".
        private static readonly Regex LetterKey = new Regex(@"(?<![A-Za-z0-9.])([A-Z])(?=:)");

        private static List<string> KeysNamed(string text)
        {
            var keys = new List<string>();
            foreach (Match m in KeyName.Matches(text)) keys.Add(m.Value == "Spacebar" ? "Space" : m.Value == "Ctrl" ? "Control" : m.Value);
            foreach (Match m in LetterKey.Matches(text)) keys.Add(m.Groups[1].Value + ":");
            keys.Sort(StringComparer.Ordinal);
            return keys;
        }

        /// <summary>Texts where a key name is an ordinary word in English (it is no key, so Thai has no reason to keep it).</summary>
        private static readonly Dictionary<string, string> NotKeys = new Dictionary<string, string>
        {
            // "Escape the building: ...": the game's choice, not the Escape key.
            ["actionhelp_AT_ExitBuilding"] = "Escape",
        };

        /// <summary>
        /// Known exceptions: Thai lines that name other keys than the English ones, for the coordinator to settle after
        /// merging (the Thai text belongs to the unit of that text).
        /// </summary>
        private static readonly string[] ThaiKeysKnown =
        {
        };

        [Fact]
        public void ThaiLinesNameTheSameKeysAsTheEnglish()
        {
            LanguageFile th = LanguageFile.Parse(File.ReadAllText(TestPaths.Thai, Encoding.UTF8));
            Assert.Equal("Control E: F1 F1 F12 F2 F5 Page Down Page Up Shift", string.Join(" ", KeysNamed("F1: keys.\nShift+F1: all.\nF2, F5, F12. Control: stop. Page Up and Page Down. E: list.").ToArray()));
            var wrong = new List<string>();
            foreach (KeyValuePair<string, string> kv in Loc.All)
            {
                if (!th.Entries.TryGetValue(kv.Key, out string thai) || thai.Length == 0) continue;
                List<string> want = KeysNamed(kv.Value);
                if (NotKeys.TryGetValue(kv.Key, out string word)) want.RemoveAll(k => k == word);
                List<string> got = KeysNamed(thai);
                if (!want.SequenceEqual(got)) wrong.Add(kv.Key + " (English " + string.Join(" ", want) + " / Thai " + string.Join(" ", got) + ")");
            }
            List<string> news = wrong.Where(w => !ThaiKeysKnown.Contains(w.Substring(0, w.IndexOf(' ')))).ToList();
            Assert.True(news.Count == 0, "Thai lines that name other keys: " + string.Join("; ", news));
        }
    }
}
