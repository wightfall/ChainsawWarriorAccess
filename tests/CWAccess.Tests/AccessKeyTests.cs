using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CWAccess.Installer;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// Alt+letter in the setup's windows, in English and in every language file of the mod: each letter belongs to one
    /// control of its window, every label and button has one, and it is a letter of the keyboard, so Alt+letter always
    /// reaches the control whose name has that letter underlined.
    /// </summary>
    public class AccessKeyTests
    {
        /// <summary>The controls of the setup window and of the update question that have an access key.</summary>
        private static readonly string[] SetupWindowKeys =
        {
            "languageLabel", "useLanguageCheck", "startGameCheck", "eventsLabel",
            "installButton", "checkButton", "folderButton", "startButton", "uninstallButton", "readmeButton", "closeButton",
        };

        private static readonly string[] UpdateDialogKeys = { "notesLabel", "yes", "no" };

        /// <summary>English, then every language file of the mod (the template is English).</summary>
        public static IEnumerable<object[]> Languages()
        {
            yield return new object[] { "en" };
            foreach (string path in Directory.GetFiles(Path.Combine(TestPaths.ModSource, "Languages"), "*.txt").OrderBy(p => p, StringComparer.Ordinal))
            {
                string code = Path.GetFileNameWithoutExtension(path);
                if (code != "template") yield return new object[] { code };
            }
        }

        /// <summary>Runs a test with the setup in a language read from a game folder of its own, then puts English back.</summary>
        private static void InLanguage(string code, Action test)
        {
            string game = TestPaths.NewTempDir();
            try
            {
                if (code != "en")
                {
                    string langs = Path.Combine(game, ModInstaller.ModFolder, "Languages");
                    Directory.CreateDirectory(langs);
                    File.Copy(Path.Combine(TestPaths.ModSource, "Languages", code + ".txt"), Path.Combine(langs, code + ".txt"));
                }
                Assert.True(SetupText.Use(game, code));
                test();
            }
            finally
            {
                SetupText.Use(null, "en");
                Directory.Delete(game, true);
            }
        }

        /// <summary>The access key of a text as Windows reads it: the character after the first single "&amp;" ("&amp;&amp;" is a plain "&amp;").</summary>
        private static char AccessKey(string text, out int markers)
        {
            char key = '\0';
            markers = 0;
            for (int i = 0; text != null && i < text.Length - 1; i++)
            {
                if (text[i] != '&') continue;
                if (text[i + 1] == '&')
                {
                    i++;
                    continue;
                }
                markers++;
                if (key == '\0') key = text[i + 1];
            }
            return key;
        }

        private static IEnumerable<Control> All(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                yield return c;
                foreach (Control child in All(c)) yield return child;
            }
        }

        /// <summary>Checks one window: the named controls have one key each, and no key is used twice.</summary>
        private static void Check(Form window, string code, string[] withKeys)
        {
            var owners = new Dictionary<char, string>();
            foreach (Control c in All(window))
            {
                bool usesKeys = c is Label l ? l.UseMnemonic : c is ButtonBase b && b.UseMnemonic;
                int count = 0;
                char key = usesKeys ? AccessKey(c.Text, out count) : '\0';
                if (key == '\0')
                {
                    Assert.False(withKeys.Contains(c.Name), code + ": \"" + c.Text + "\" has no access key (an & before a letter)");
                    continue;
                }
                Assert.True(count == 1, code + ": \"" + c.Text + "\" has " + count + " access keys; Windows uses only the first");
                Assert.True(char.IsLetterOrDigit(key), code + ": the access key of \"" + c.Text + "\" is '" + key + "', not a letter of the keyboard");
                char upper = char.ToUpper(key, CultureInfo.InvariantCulture);
                Assert.False(owners.TryGetValue(upper, out string other), code + ": Alt+" + key + " is both \"" + other + "\" and \"" + c.Text + "\" in " + window.GetType().Name);
                owners[upper] = c.Text;
            }
            foreach (string name in withKeys) Assert.True(window.Controls.ContainsKey(name), name + " is missing from " + window.GetType().Name);
        }

        /// <summary>The setup window: Alt+letter reaches one control, in every language.</summary>
        [Theory]
        [MemberData(nameof(Languages))]
        public void EveryAccessKeyOfTheSetupWindowIsUnique(string code)
        {
            InLanguage(code, () =>
            {
                using (var form = new MainForm(new Options()))
                {
                    Check(form, code, SetupWindowKeys);
                }
            });
        }

        /// <summary>The update question, both for an update from GitHub and for a first install from the setup itself.</summary>
        [Theory]
        [MemberData(nameof(Languages))]
        public void EveryAccessKeyOfTheUpdateQuestionIsUnique(string code)
        {
            InLanguage(code, () =>
            {
                using (var update = new UpdateDialog("Chainsaw Warrior Access 9.9.9 is available (you have 0.3.8).", "- more & better", download: true, installed: true))
                {
                    Check(update, code, UpdateDialogKeys);
                }
                using (var first = new UpdateDialog("This setup contains Chainsaw Warrior Access 0.3.8 (the mod is not installed yet).", null, download: false, installed: false))
                {
                    Check(first, code, UpdateDialogKeys);
                }
            });
        }

        /// <summary>The Thai keys that used to clash: Install and Check for updates, Events and Start the game.</summary>
        [Fact]
        public void TheThaiKeysThatClashedAreApart()
        {
            InLanguage("th", () =>
            {
                using (var form = new MainForm(new Options()))
                {
                    Assert.NotEqual(AccessKey(form.Controls["installButton"].Text, out _), AccessKey(form.Controls["checkButton"].Text, out _));
                    Assert.NotEqual(AccessKey(form.Controls["eventsLabel"].Text, out _), AccessKey(form.Controls["startButton"].Text, out _));
                }
            });
        }
    }
}
