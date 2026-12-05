using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace CWAccess.Installer
{
    /// <summary>
    /// The setup window's texts. English is built in (the second argument of T); translations are the [setup]
    /// section of the mod's language files (CWAccess\Languages\code.txt), read from the built-in package or the
    /// game folder. The first language is the mod's Language setting, else the Windows display language.
    /// </summary>
    public static class SetupText
    {
        private const string PayloadLanguages = "CWAccess/Languages/";
        private static Dictionary<string, string> table = new Dictionary<string, string>();

        public sealed class Choice
        {
            public string Code;
            public string Name;

            public override string ToString()
            {
                return Name;
            }
        }

        /// <summary>The language used now ("en" for English).</summary>
        public static string Current { get; private set; } = "en";

        public static string T(string key, string english)
        {
            try
            {
                return table.TryGetValue(key, out string t) && t.Length > 0 && LanguageFile.PlaceholdersMatch(english, t) ? t : english;
            }
            catch (Exception ex)
            {
                // A line that cannot be checked never stops the setup: the English line instead.
                LogOnce(key, ex);
                return english;
            }
        }

        public static string F(string key, string english, params object[] args)
        {
            try
            {
                return string.Format(T(key, english), args);
            }
            catch (Exception ex)
            {
                // A translation with a stray brace: the English line instead, as it is when even that cannot be filled in.
                LogOnce(key, ex);
                try
                {
                    return string.Format(english, args);
                }
                catch (Exception)
                {
                    return english;
                }
            }
        }

        /// <summary>Picks the first language: the mod's setting, else Windows, when a file exists for it.</summary>
        public static void Init(string gameDir)
        {
            string setting = gameDir != null ? new ModInstaller(gameDir).ReadLanguage() : null;
            string code = setting != null && !string.Equals(setting, "auto", StringComparison.OrdinalIgnoreCase)
                ? setting
                : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            if (!Use(gameDir, code)) Use(gameDir, "en");
        }

        /// <summary>Switches language; false when there is no file for it (then nothing changes).</summary>
        public static bool Use(string gameDir, string code)
        {
            if (string.IsNullOrEmpty(code) || string.Equals(code, "en", StringComparison.OrdinalIgnoreCase))
            {
                table = new Dictionary<string, string>();
                Current = "en";
                return true;
            }
            string text = ReadFile(gameDir, code);
            if (text == null) return false;
            LanguageFile f;
            try
            {
                f = LanguageFile.Parse(text);
            }
            catch (Exception)
            {
                // Not a language file after all: nothing changes.
                return false;
            }
            table = f.Sections.TryGetValue("setup", out Dictionary<string, string> s) ? s : new Dictionary<string, string>();
            Current = code;
            return true;
        }

        /// <summary>English and every language of the built-in package and the game folder.</summary>
        public static List<Choice> Available(string gameDir)
        {
            var found = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> kv in PayloadFiles()) found[kv.Key] = Name(kv.Value, kv.Key);
            if (gameDir != null)
            {
                string dir = Path.Combine(gameDir, ModInstaller.ModFolder, "Languages");
                if (Directory.Exists(dir))
                {
                    foreach (string path in Directory.GetFiles(dir, "*.txt"))
                    {
                        string code = Path.GetFileNameWithoutExtension(path);
                        if (string.Equals(code, "template", StringComparison.OrdinalIgnoreCase) || string.Equals(code, "en", StringComparison.OrdinalIgnoreCase)) continue;
                        try
                        {
                            found[code] = Name(File.ReadAllText(path, Encoding.UTF8), code);
                        }
                        catch (Exception ex)
                        {
                            // A file being saved, locked or unreadable: the window still opens, without that language.
                            LogOnce(path, ex);
                        }
                    }
                }
            }
            var list = new List<Choice> { new Choice { Code = "en", Name = "English" } };
            foreach (KeyValuePair<string, string> kv in found) list.Add(new Choice { Code = kv.Key, Name = kv.Value });
            return list;
        }

        private static readonly HashSet<string> logged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Writes a text or file the setup could not use to its log, once per run, for translators.</summary>
        private static void LogOnce(string what, Exception ex)
        {
            lock (logged)
            {
                if (!logged.Add(Current + "|" + what)) return;
            }
            SetupLog.Write("Setup text or language file not used, English is shown instead: " + Current + ", " + what + ": " + ex.Message);
        }

        private static string Name(string text, string code)
        {
            string n = LanguageFile.Parse(text).Name;
            return string.IsNullOrEmpty(n) ? code : n;
        }

        private static string ReadFile(string gameDir, string code)
        {
            if (gameDir != null)
            {
                string path = Path.Combine(gameDir, ModInstaller.ModFolder, "Languages", code + ".txt");
                try
                {
                    if (File.Exists(path)) return File.ReadAllText(path, Encoding.UTF8);
                }
                catch (Exception ex)
                {
                    // Locked, unreadable or not a file name: the built-in copy, if there is one.
                    LogOnce(path, ex);
                }
            }
            return PayloadFiles().TryGetValue(code, out string t) ? t : null;
        }

        /// <summary>Language files inside the built-in package: code -> text.</summary>
        private static Dictionary<string, string> PayloadFiles()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
                {
                    if (s == null) return d;
                    using (var zip = new ZipArchive(s, ZipArchiveMode.Read))
                    {
                        foreach (ZipArchiveEntry e in zip.Entries)
                        {
                            if (!e.FullName.StartsWith(PayloadLanguages, StringComparison.OrdinalIgnoreCase) || !e.Name.EndsWith(".txt")) continue;
                            string code = Path.GetFileNameWithoutExtension(e.Name);
                            if (code == "template") continue;
                            using (var r = new StreamReader(e.Open(), Encoding.UTF8)) d[code] = r.ReadToEnd();
                        }
                    }
                }
            }
            catch (Exception)
            {
                // No usable package: English and the game folder's files.
            }
            return d;
        }
    }
}
