using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CWAccess.Nav;
using UnityEngine;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The README's key tables, the Shift+F1 list and the keys the mod handles agree: a player finds every key in both
    /// places, and nothing is promised that the mod does not do.
    /// </summary>
    public class KeyDocsTests : ModTest
    {
        // Key names as the README and the help texts write them. Longer names first: "Shift+Tab" is not also "Tab",
        // "Page Up" is not also "Up".
        private static readonly string[] Names =
        {
            "Control+Shift+D", "Shift+F1", "Shift+Tab", "Page Up", "Page Down", "number pad", "1 to 4", "Backspace", "Escape",
            "Control", "Enter", "Space", "Home", "End", "Tab", "Left", "Right", "Up", "Down", "F12", "F1", "F2", "F5", "letter",
        };

        /// <summary>The keys the key part of a "Key: what it does" line names: one letter ("E", "Shift+E"), or named keys.</summary>
        private static List<string> KeysIn(string part)
        {
            var keys = new List<string>();
            string p = part.Trim();
            if (Regex.IsMatch(p, "^(Shift\\+)?[A-Z]$"))
            {
                keys.Add(p);
                return keys;
            }
            foreach (string name in Names)
            {
                string pattern = "(?<![\\w+])" + Regex.Escape(name) + "(?![\\w+])";
                if (!Regex.IsMatch(p, pattern)) continue;
                keys.Add(name);
                p = Regex.Replace(p, pattern, " ");
            }
            return keys;
        }

        /// <summary>The keys of the README's key tables, the setup program's own window left out.</summary>
        private static SortedSet<string> ReadmeKeys()
        {
            var keys = new SortedSet<string>(StringComparer.Ordinal);
            bool inKeys = false;
            string part = null;
            foreach (string raw in File.ReadAllLines(Path.Combine(TestPaths.Root, "README.md")))
            {
                string line = raw.Trim();
                if (line.StartsWith("## "))
                {
                    inKeys = line == "## Keys";
                    part = null;
                    continue;
                }
                if (!inKeys) continue;
                if (line.StartsWith("### "))
                {
                    part = line.Substring(4).Trim();
                    continue;
                }
                if (part == "Setup window" || !line.StartsWith("|") || line.StartsWith("|-") || line.StartsWith("| Key |")) continue;
                foreach (string k in KeysIn(line.Split('|')[1])) keys.Add(k);
            }
            return keys;
        }

        /// <summary>The keys the Shift+F1 list names (the sound cues and the section titles left out).</summary>
        private static SortedSet<string> ListKeys()
        {
            var keys = new SortedSet<string>(StringComparer.Ordinal);
            foreach (NavItem item in KeyHelp.AllKeysItems())
            {
                if (item.Group == "cues" || item.Key.StartsWith("h_")) continue;
                // "E: list your equipment; Shift+E: open the equipment cards screen."
                foreach (string clause in item.Speak().Split(new[] { "; " }, StringSplitOptions.None))
                {
                    int colon = clause.IndexOf(':');
                    if (colon > 0) keys.UnionWith(KeysIn(clause.Substring(0, colon)));
                }
            }
            return keys;
        }

        /// <summary>How the README and Shift+F1 name a key the mod handles. screenKey: a screen's own key (a letter is a command there).</summary>
        private static string[] NamesOf(KeyCode k, bool screenKey)
        {
            if (k >= KeyCode.A && k <= KeyCode.Z)
            {
                if (screenKey || k == KeyCode.I) return new[] { k.ToString() };
                // Everywhere else a letter jumps to an item; with Control and Shift, D writes the screen to the log.
                return k == KeyCode.D ? new[] { "letter", "Control+Shift+D" } : new[] { "letter" };
            }
            if (k >= KeyCode.Alpha1 && k <= KeyCode.Alpha4) return new[] { "1 to 4" };
            if (k >= KeyCode.Keypad1 && k <= KeyCode.Keypad4) return new[] { "1 to 4", "number pad" };
            switch (k)
            {
                case KeyCode.UpArrow: return new[] { "Up" };
                case KeyCode.DownArrow: return new[] { "Down" };
                case KeyCode.LeftArrow: return new[] { "Left" };
                case KeyCode.RightArrow: return new[] { "Right" };
                case KeyCode.Home: return new[] { "Home" };
                case KeyCode.End: return new[] { "End" };
                case KeyCode.PageUp: return new[] { "Page Up" };
                case KeyCode.PageDown: return new[] { "Page Down" };
                case KeyCode.Return: return new[] { "Enter" };
                case KeyCode.KeypadEnter: return new[] { "Enter", "number pad" };
                case KeyCode.Space: return new[] { "Space" };
                case KeyCode.Escape: return new[] { "Escape" };
                case KeyCode.Backspace: return new[] { "Backspace" };
                case KeyCode.Tab: return new[] { "Tab", "Shift+Tab" };
                case KeyCode.F1: return new[] { "F1", "Shift+F1" };
                case KeyCode.F2: return new[] { "F2" };
                case KeyCode.F5: return new[] { "F5" };
                case KeyCode.F12: return new[] { "F12" };
                case KeyCode.LeftControl:
                case KeyCode.RightControl:
                    return new[] { "Control" };
                default: return null;
            }
        }

        /// <summary>Every key in the README's key tables is in the Shift+F1 list, and every key of that list is in the README.</summary>
        [Fact]
        public void TheReadmeAndTheListOfAllKeysNameTheSameKeys()
        {
            SortedSet<string> readme = ReadmeKeys();
            SortedSet<string> list = ListKeys();
            Assert.Contains("F12", readme);
            Assert.Contains("Shift+E", list);
            Assert.True(readme.SetEquals(list), "Only in the README: " + string.Join(", ", readme.Except(list))
                                                + ". Only in Shift+F1: " + string.Join(", ", list.Except(readme)) + ".");
        }

        /// <summary>Every key the mod handles, everywhere or on one screen, is in the README and in the Shift+F1 list.</summary>
        [Fact]
        public void EveryKeyTheModHandlesIsInTheReadmeAndTheListOfAllKeys()
        {
            SortedSet<string> readme = ReadmeKeys();
            SortedSet<string> list = ListKeys();
            var missing = new SortedSet<string>(StringComparer.Ordinal);
            Action<string, string[]> check = (where, names) =>
            {
                if (names == null) missing.Add(where + ": no name in this test");
                else foreach (string n in names) if (!readme.Contains(n) || !list.Contains(n)) missing.Add(where + ": " + n);
            };
            foreach (KeyCode k in Enum.GetValues(typeof(KeyCode)))
            {
                if (AccessController.Handles(k)) check(k.ToString(), NamesOf(k, screenKey: false));
            }
            // The keys of single screens (the board's letters, the shop's arrows), in the screens' code.
            var screenKeys = new HashSet<KeyCode>();
            foreach (string path in Directory.GetFiles(TestPaths.ModSource, "*.cs", SearchOption.AllDirectories))
            {
                if (path.Contains("\\obj\\") || path.Contains("\\bin\\") || Path.GetFileName(path) == "AccessController.cs") continue;
                foreach (Match m in Regex.Matches(File.ReadAllText(path), "(?:case\\s+|key\\s*==\\s*)KeyCode\\.(\\w+)"))
                {
                    var k = (KeyCode)Enum.Parse(typeof(KeyCode), m.Groups[1].Value);
                    // "No key", as in a list no key opened.
                    if (k == KeyCode.None) continue;
                    screenKeys.Add(k);
                    check(k + " (" + Path.GetFileName(path) + ")", NamesOf(k, screenKey: true));
                }
            }
            // The board's letters were found: the search above still matches how the screens are written.
            Assert.Contains(KeyCode.F, screenKeys);
            Assert.Contains(KeyCode.L, screenKeys);
            Assert.True(missing.Count == 0, "Keys missing from the README or Shift+F1: " + string.Join("; ", missing));
        }

        /// <summary>The keys the list of all keys used to leave out (finding E3#10) are in it now.</summary>
        [Fact]
        public void TheListOfAllKeysNamesTheKeysItLeftOut()
        {
            SortedSet<string> list = ListKeys();
            foreach (string key in new[] { "Shift+Tab", "number pad", "Control", "Control+Shift+D", "Home", "End", "Tab", "letter" })
            {
                Assert.Contains(key, list);
            }
        }

        /// <summary>The general keys say "Escape or Backspace" wherever both work, and F12 says that it names the voice.</summary>
        [Fact]
        public void TheGeneralKeysAreWordedTheSameEverywhere()
        {
            foreach (string key in new[] { "help_global", "help_menu", "keys_back", "keys_back_close" })
            {
                foreach (string line in KeyHelp.Lines(key))
                {
                    if (line.Contains("Escape")) Assert.Contains("Escape or Backspace", line);
                }
            }
            Assert.Contains(KeyHelp.Lines("help_global"), l => l.StartsWith("F12:") && l.Contains("voice"));
            string readme = File.ReadAllText(Path.Combine(TestPaths.Root, "README.md"));
            Assert.Contains("| Escape or Backspace |", readme);
            Assert.Contains("Escape or Backspace, or Shift+F1 again, to", readme);
        }
    }
}
