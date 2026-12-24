using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace CWAccess.Game
{
    /// <summary>
    /// Translation of the game's own texts (menus, cards, messages, tutorials) for speech only: the screen keeps the
    /// game's English, whose fonts have no other alphabets. File CWAccess\Languages\game\code.txt:
    ///   [keys]   game text key = translation          (the keys of the game's text table)
    ///   [texts]  English text on screen = translation  (texts the game does not take from its table)
    /// Texts with %name parts (filled in by the game) are matched with those parts as wildcards; a filled-in part
    /// that is itself a known text is translated too. Languages\game\template.txt is written on the player's
    /// computer from the game's own table and the screens' texts (the game's texts are not shipped with the mod).
    /// </summary>
    internal static class GameText
    {
        private sealed class Pattern
        {
            public Regex Match;
            public string Translation;
            public string[] Names;
        }

        private static Dictionary<string, string> byKey = new Dictionary<string, string>();
        private static Dictionary<string, string> byText = new Dictionary<string, string>();
        private static List<Pattern> patterns;

        /// <summary>
        /// Texts already translated for speech: the screens are read again several times a second and their texts rarely
        /// change, so each is worked out once. Emptied whenever the translation changes; kept small.
        /// </summary>
        private static readonly Dictionary<string, string> spoken = new Dictionary<string, string>();
        private const int SpokenLimit = 4000;
        private static readonly Regex Token = new Regex(@"%([A-Za-z]+)");
        private static readonly SortedDictionary<string, bool> screenTexts = new SortedDictionary<string, bool>(StringComparer.Ordinal);
        private static string modDir;
        private static int templateTexts = -1;
        private static bool earlierTextsKept;

        /// <summary>The file in use, for live reloading (null when none).</summary>
        public static string FilePath { get; private set; }

        public static bool Active => byKey.Count > 0 || byText.Count > 0;

        /// <summary>The game's text table (key -> English), null before the game loaded it.</summary>
        public static Dictionary<string, string> Table => R.GetStatic<Dictionary<string, string>>(typeof(CLocalisationManager), "mpCurrentLanguage");

        public static int KeyCount => byKey.Count;

        public static int TextCount => byText.Count;

        /// <summary>
        /// The game's texts that tell a mouse player where to press or look, as the mod says them in English: with its
        /// keys. Said in every language whose file has no line of its own for them; the screen keeps the game's text.
        /// Each keeps the game's %words.
        /// </summary>
        internal static readonly Dictionary<string, string> KeyboardKeys = new Dictionary<string, string>
        {
            ["CharCreation_End"] = "Now you have created Chainsaw Warrior, it is time to temper him in battle. You have 60 minutes to save New York. Choose Begin mission to begin your mission or Buy equipment to examine your equipment.",
            ["Tutorial_NewGame1Clock"] = "Game-time clock (T says the time left) counts down to zero. When it reaches zero, the game is over and Darkness has won.",
            ["Tutorial_NewGame1DayNight"] = "Day/Night indicator (T also says whether it is night) - once over 30 minutes of game-time have passed it will be dark and, unless you have items to help you, things will get tougher.",
            ["Tutorial_NewGame4Message"] = "To progress through the game, press F to turn the house card over. The actions available to you are said as choices (A says them again, 1 to 4 use them) and change depending on the current card, your skills and equipment. All rolls are made using a 6 sided die.",
            ["Tutorial_NewGame4Equipment"] = "Press E at any time to list your equipment, or Shift+E to open the equipment cards screen when the game allows it. Some items are used automatically, others you select to deploy. Press I on an item to hear the text of its card.",
            ["Tutorial_NewGame5Message"] = "W says your Endurance. As the mission progresses you will encounter Venom infected enemies such as Zombies and radioactive traps and enemies such as Mutant Things.",
            ["Tutorial_NewGame5Endurance"] = "Any level of Venom infection and Radiation absorption is measured against your Endurance (W says all three).",
            ["Tutorial_Equipment"] = "An Item choice has appeared. Choosing it will allow you to select the item and use it. You can list all your equipment at any time with E. Any modifiers are automatically added to stats here.",
            ["EquipmentSelect_Default"] = "Press I on a card to hear everything printed on it, also whether the item is electric and whether it is C.A.T.S compatible.",
            ["EquipmentSelect_SelectClip"] = "Select item to assign spare Clip to.\nPress Enter on a card to choose it, or I to hear everything printed on it.",
            ["EquipmentSelect_SelectRefill"] = "Select item for refill.\nPress Enter on a card to choose it, or I to hear everything printed on it.",
            ["EquipmentSelect_Discard"] = "Select an Item to discard.\nPress Enter twice on a card to discard it, or I to hear everything printed on it.",
            ["EquipmentSelect_PointsInformation"] = "Left and Right arrows switch between item types. You are only allowed 1 Gun & Hvy Weapon.\nPress Enter on items to select them or put them back. Stats show hit power & lower is better!",
            ["EquipmentSelect_SelectItemText"] = "Select item.\nPress Enter on a card to choose it, or I to hear everything printed on it.",
            ["EquipmentSelect_SelectWeaponText"] = "Select weapon.\nPress Enter on a card to choose it, or I to hear everything printed on it.",
            ["Announcement_CombatAutoWin"] = "Your combat skill is so much higher than the enemy score, that they can't win. Choose Fight without rolling to overpower them and move on.",
            ["Announcement_DefaultTextSecretPassage"] = "You are in a secret passage. Choose Bypass Card to skip the card, or press F to turn it over.\n\nHouse Card Info\nCurrent Deck: %deckNumber\nCurrent Card: %cardCurrent/%cardTotal",
            ["Announcement_ShootAutoLose"] = "You can't destroy the enemy with this weapon combination. Choose Shoot without rolling to continue.",
            ["Announcement_ShootAutoWin"] = "You can't fail to destroy the target with this weapon combination. Choose Shoot without rolling to complete their destruction.",
        };

        /// <summary>The same for texts on screen that are not in the game's text table, by their English on screen.</summary>
        internal static readonly Dictionary<string, string> KeyboardTexts = new Dictionary<string, string>
        {
            ["This is the game-time clock (see top-left) and it counts down to zero. When it reaches zero, the game is over and Darkness has won."] =
                "This is the game-time clock (T says the time left) and it counts down to zero. When it reaches zero, the game is over and Darkness has won.",
            ["Day/Night indicator (also top-left) - once 30 minutes of game time have passed it will be dark and, unless you have items to help you, things will get tougher."] =
                "Day/Night indicator (T also says whether it is night) - once 30 minutes of game time have passed it will be dark and, unless you have items to help you, things will get tougher.",
            ["Endurance tracks how much damage you can take from poison and radiation. The maximum damage you can take is displayed in the bottom right of the screen."] =
                "Endurance tracks how much damage you can take from poison and radiation. W says the maximum damage you can take.",
            ["You may use the Equipment Button at any time to view your equipment. Some items are used automatically, others you select to deploy. See the text on each item card for more information."] =
                "Press E at any time to list your equipment. Some items are used automatically, others you select to deploy. Press I on an item to hear the text of its card.",
            ["Electrically powered items display a yellow power icon. Those with CATS compatibility display a red checker patten within the red square, and CATS will be written when attached."] =
                "Press I on an item to hear whether it is electrically powered, whether it is CATS compatible and whether CATS is attached.",
        };

        public static void Use(string dir, string code)
        {
            modDir = dir;
            FilePath = null;
            LanguageFile file = null;
            string path = dir != null && code != "en" ? Path.Combine(GameDir(dir), code + ".txt") : null;
            if (path != null && File.Exists(path))
            {
                FilePath = path;
                try
                {
                    file = LanguageFile.Load(path);
                }
                catch (Exception e)
                {
                    Log.Error("Could not read " + path + ": " + e.Message);
                }
            }
            // English too: it has the keyboard wording of the game's mouse instructions.
            Load(file ?? new LanguageFile());
            if (file != null) Log.Info("Game texts: " + byKey.Count + " keys and " + byText.Count + " screen texts translated (" + path + ")");
        }

        /// <summary>Tests: no translation and no texts collected.</summary>
        internal static void ResetForTests()
        {
            Use(null, "en");
            screenTexts.Clear();
            templateTexts = -1;
            earlierTextsKept = false;
        }

        /// <summary>Takes the translations of a parsed file (also used by the tests).</summary>
        public static void Load(LanguageFile f)
        {
            byKey = new Dictionary<string, string>();
            byText = new Dictionary<string, string>();
            patterns = null;
            spoken.Clear();
            if (f.Sections.TryGetValue("keys", out Dictionary<string, string> keys))
            {
                foreach (KeyValuePair<string, string> kv in keys) if (kv.Value.Length > 0) byKey[kv.Key] = kv.Value;
            }
            if (f.Sections.TryGetValue("texts", out Dictionary<string, string> texts))
            {
                foreach (KeyValuePair<string, string> kv in texts) if (kv.Value.Length > 0) byText[TextUtil.CleanRaw(kv.Key)] = kv.Value;
            }
            // Where the file has no line of its own, the English keyboard wording beats the game's mouse wording.
            foreach (KeyValuePair<string, string> kv in KeyboardKeys) if (!byKey.ContainsKey(kv.Key)) byKey[kv.Key] = kv.Value;
            foreach (KeyValuePair<string, string> kv in KeyboardTexts)
            {
                string shown = TextUtil.CleanRaw(kv.Key);
                if (!byText.ContainsKey(shown)) byText[shown] = kv.Value;
            }
        }

        public static string GameDir(string dir)
        {
            return Path.Combine(Path.Combine(dir, "Languages"), "game");
        }

        /// <summary>The translation of a game text key, or the English text given.</summary>
        public static string ForKey(string key, string english)
        {
            BuildPatterns();
            return key != null && byKey.TryGetValue(key, out string t) ? t : english;
        }

        /// <summary>True when the translation has the same %words as the English (the game fills them in).</summary>
        public static bool SameWords(string english, string translation)
        {
            var a = new HashSet<string>();
            foreach (Match m in Token.Matches(english ?? string.Empty)) a.Add(m.Groups[1].Value);
            var b = new HashSet<string>();
            foreach (Match m in Token.Matches(translation ?? string.Empty)) b.Add(m.Groups[1].Value);
            return a.SetEquals(b);
        }

        /// <summary>Translates a text as shown on screen (whole text or a known pattern); unchanged when unknown.</summary>
        public static string Speak(string text)
        {
            if (!Active || string.IsNullOrEmpty(text)) return text;
            if (spoken.TryGetValue(text, out string known)) return known;
            string result = Translate(text);
            // Only once the game's text table is there: before that nothing can be translated yet.
            if (patterns != null)
            {
                if (spoken.Count >= SpokenLimit) spoken.Clear();
                spoken[text] = result;
            }
            return result;
        }

        private static string Translate(string text)
        {
            string clean = TextUtil.CleanRaw(text);
            BuildPatterns();
            if (byText.TryGetValue(clean, out string t)) return t;
            if (patterns == null) return text;
            foreach (Pattern p in patterns)
            {
                Match m = p.Match.Match(clean);
                if (!m.Success) continue;
                // All parts in one pass, each by its whole name: one name can be the start of another
                // (%diceplayerhth, %diceplayerhthroll).
                return Token.Replace(p.Translation, part =>
                {
                    string name = part.Groups[1].Value;
                    if (Array.IndexOf(p.Names, name) < 0) return part.Value;
                    string value = m.Groups[name].Value;
                    return byText.TryGetValue(value, out string v) ? v : value;
                });
            }
            return text;
        }

        /// <summary>From every translated key: its English text (as the game shows it) and translation.</summary>
        private static void BuildPatterns()
        {
            if (patterns != null) return;
            Dictionary<string, string> table = Table;
            if (table == null) return;
            patterns = new List<Pattern>();
            foreach (KeyValuePair<string, string> kv in new List<KeyValuePair<string, string>>(byKey))
            {
                if (!table.TryGetValue(kv.Key, out string english)) continue;
                english = TextUtil.CleanRaw(english);
                if (english.Length == 0) continue;
                if (!SameWords(english, kv.Value))
                {
                    // A filled-in part would be lost (an enemy's name...): the English line is said instead.
                    byKey.Remove(kv.Key);
                    Log.Warn("Game text translation ignored, its %words differ from English: " + kv.Key);
                    continue;
                }
                if (english.IndexOf('%') < 0)
                {
                    if (!byText.ContainsKey(english)) byText[english] = kv.Value;
                    continue;
                }
                Pattern p = MakePattern(english, kv.Value);
                if (p != null) patterns.Add(p);
            }
            // Longer patterns first: they are more specific.
            patterns.Sort((a, b) => b.Match.ToString().Length.CompareTo(a.Match.ToString().Length));
        }

        private static Pattern MakePattern(string english, string translation)
        {
            var names = new List<string>();
            string rx = "^" + Token.Replace(Regex.Escape(english), m =>
            {
                string n = m.Groups[1].Value;
                if (names.Contains(n)) return @"\k<" + n + ">";
                names.Add(n);
                return "(?<" + n + ">.+?)";
            }) + "$";
            try
            {
                return new Pattern { Match = new Regex(rx), Translation = translation, Names = names.ToArray() };
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        // ------------------------------------------------------------------ template for translators

        /// <summary>
        /// Called when a scene starts: remembers the texts of its screens that are not in the game's text table and
        /// keeps Languages\game\template.txt up to date with them and with the table.
        /// </summary>
        public static void CollectScene()
        {
            try
            {
                Dictionary<string, string> table = Table;
                var known = new HashSet<string>();
                if (table != null) foreach (string v in table.Values) known.Add(TextUtil.CleanRaw(v));
                foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(typeof(UILabel)))
                {
                    var l = o as UILabel;
                    if (l == null) continue;
                    string t = TextUtil.CleanRaw(l.text);
                    if (IsTranslatable(t) && !known.Contains(t)) screenTexts[t] = true;
                }
                if (modDir != null && table != null && screenTexts.Count != templateTexts) WriteTemplate(modDir);
            }
            catch (Exception e)
            {
                Log.Error("Collecting screen texts failed: " + e.Message);
            }
        }

        /// <summary>Texts worth translating: something with letters, not a placeholder of the scene files.</summary>
        public static bool IsTranslatable(string t)
        {
            if (string.IsNullOrEmpty(t) || t == "New Label" || t == "Label" || t == "Text") return false;
            int letters = 0;
            foreach (char c in t) if (char.IsLetter(c)) letters++;
            return letters >= 2;
        }

        /// <summary>The "##### " headings of the game's text keys, in order.</summary>
        public static readonly string[] CategoryOrder =
        {
            "Menus and screens", "Character creation", "Messages", "Enemies", "Traps", "Rooms", "Equipment", "End of game and achievements", "Other texts",
        };

        /// <summary>The heading a key of the game's text table belongs under (by the part before its first "_").</summary>
        public static string Category(string key)
        {
            int u = key.IndexOf('_');
            string p = u > 0 ? key.Substring(0, u) : key;
            switch (p)
            {
                case "Universal": case "FrontEnd": case "Splash": case "Options": case "Pause": case "Save": case "Load": case "Quit":
                case "Difficulty": case "Help": case "Credits": case "SocialMedia": case "MoGraphics": case "Reveal": case "LeaderBoard":
                    return "Menus and screens";
                case "CharCreation": case "Attribute": case "ST": case "Skill":
                    return "Character creation";
                case "Announcement": case "PlayerAction": case "LuckyShot": case "ExtraWound": case "Tutorial": case "CardBack":
                    return "Messages";
                case "Enemy": case "EnemySelect":
                    return "Enemies";
                case "Trap":
                    return "Traps";
                case "Other":
                    return "Rooms";
                case "Item": case "EquipmentSelect":
                    return "Equipment";
                case "EndGame": case "PersonalStats":
                    return "End of game and achievements";
            }
            return p.StartsWith("Achievement", StringComparison.Ordinal) ? "End of game and achievements" : "Other texts";
        }

        /// <summary>Writes the template: the game's whole text table under [keys] and the screens' texts under [texts].</summary>
        public static string WriteTemplate(string dir)
        {
            string folder = GameDir(dir);
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "template.txt");
            if (!earlierTextsKept) KeepEarlierTexts(path);
            var sb = new StringBuilder();
            sb.Append("# Language: (name of your language)\r\n");
            sb.Append("# Translation of Chainsaw Warrior's own texts, spoken by the mod (the screen stays English).\r\n");
            sb.Append("# Copy this file to <code>.txt (th.txt, de.txt ...) next to it and translate the right side of each line.\r\n");
            sb.Append("# Keep %words (the game fills them in) and \\n (line breaks). Lines you leave in English stay English.\r\n");
            sb.Append("# Texts that tell a mouse player where to press or look are given as the mod says them, with its keys.\r\n");
            sb.Append("# Written by the mod from the game on this computer; it grows as you visit more screens, in every game.\r\n");
            sb.Append("# Search for ##### to jump between the groups.\r\n");
            sb.Append("[keys]\r\n");
            Dictionary<string, string> table = Table;
            if (table != null)
            {
                var lines = new List<KeyValuePair<string, string>>();
                // What the mod says is what gets translated: the keyboard wording rather than the game's mouse wording.
                foreach (KeyValuePair<string, string> kv in table) lines.Add(new KeyValuePair<string, string>(kv.Key, OneLine(KeyboardKeys.TryGetValue(kv.Key, out string keys) ? keys : kv.Value)));
                LanguageFile.AppendGrouped(sb, lines, Category, CategoryOrder);
            }
            sb.Append("\r\n##### Screen texts (not in the game's table)\r\n");
            sb.Append("[texts]\r\n");
            foreach (string t in screenTexts.Keys)
            {
                // A line's key ends at the first "=", and "[...]" or "#..." lines mean something else: such texts cannot be listed.
                if (t.IndexOf('=') < 0 && !t.StartsWith("[") && !t.StartsWith("#")) sb.Append(t).Append(" = ").Append(OneLine(KeyboardTexts.TryGetValue(t, out string keys) ? keys : t)).Append("\r\n");
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
            templateTexts = screenTexts.Count;
            return path;
        }

        /// <summary>
        /// Takes in the screen texts of the template written in an earlier game, once, before the first template of this
        /// game is written: not every game visits every screen (the tutorial's, for one), and the template only grows.
        /// </summary>
        private static void KeepEarlierTexts(string path)
        {
            earlierTextsKept = true;
            if (!File.Exists(path)) return;
            try
            {
                LanguageFile earlier = LanguageFile.Load(path);
                if (!earlier.Sections.TryGetValue("texts", out Dictionary<string, string> texts)) return;
                foreach (string t in texts.Keys) if (IsTranslatable(t)) screenTexts[t] = true;
            }
            catch (Exception e)
            {
                Log.Error("Could not read the earlier " + path + ": " + e.Message);
            }
        }

        private static string OneLine(string s)
        {
            return (s ?? string.Empty).Replace("\r", string.Empty).Replace("\n", "\\n");
        }
    }
}
