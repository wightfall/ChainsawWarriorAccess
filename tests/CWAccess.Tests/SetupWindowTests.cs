using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using CWAccess.Installer;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The setup window as a screen reader meets it. The window is built but never shown, so nothing is looked up on
    /// GitHub, no game is searched for and nothing is installed.
    /// </summary>
    public class SetupWindowTests
    {
        /// <summary>The controls Tab reaches, top to bottom and left to right as they are on the screen.</summary>
        private static readonly string[] TabOrder =
        {
            "languageBox", "useLanguageCheck", "startGameCheck", "events",
            "installButton", "checkButton", "folderButton", "startButton", "uninstallButton", "readmeButton", "closeButton",
        };

        /// <summary>Builds the setup window without showing it, in the given language, then puts English back.</summary>
        private sealed class Window : IDisposable
        {
            private readonly string game;

            public Window(string language = "en", string modLanguage = null)
            {
                game = TestPaths.NewTempDir();
                string langs = Path.Combine(game, ModInstaller.ModFolder, "Languages");
                Directory.CreateDirectory(langs);
                File.Copy(TestPaths.Thai, Path.Combine(langs, "th.txt"));
                Assert.True(SetupText.Use(game, language));
                Form = new MainForm(new Options { ModLanguage = modLanguage });
                Events.Announcer = null;
            }

            public MainForm Form { get; }

            public StatusBox Events => (StatusBox)Form.Controls["events"];

            public ComboBox LanguageBox => (ComboBox)Form.Controls["languageBox"];

            public Control this[string name] => Form.Controls[name];

            /// <summary>Puts English and Thai in the language box, as the window does when it starts.</summary>
            public void OfferLanguages()
            {
                LanguageBox.Items.Add(new SetupText.Choice { Code = "en", Name = "English" });
                LanguageBox.Items.Add(new SetupText.Choice { Code = "th", Name = "ไทย (Thai)" });
                LanguageBox.SelectedIndex = SetupText.Current == "th" ? 1 : 0;
            }

            public void Dispose()
            {
                Form.Dispose();
                SetupText.Use(null, "en");
                try
                {
                    Directory.Delete(game, true);
                }
                catch (IOException)
                {
                    // A temporary folder; Windows cleans it eventually.
                }
            }
        }

        /// <summary>Raises a control's event as Windows Forms does, through its protected On... method.</summary>
        private static void Raise(Control control, string method, EventArgs e)
        {
            MethodInfo m = control.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { e.GetType() }, null);
            Assert.NotNull(m);
            m.Invoke(control, new object[] { e });
        }

        /// <summary>
        /// --mod-language gives the mod exactly that setting ("auto" too, or a language the setup has no file for) until the
        /// player chooses a language in the window; what cannot be a language is not written.
        /// </summary>
        [Fact]
        public void TheModGetsTheLanguageGivenOnTheCommandLine()
        {
            foreach (string given in new[] { "auto", "de", "th" })
            {
                using (var w = new Window("en", given))
                {
                    Assert.True(((CheckBox)w["useLanguageCheck"]).Checked);
                    Assert.Equal(given, w.Form.ModLanguage);
                }
            }
            using (var w = new Window("en", "auto"))
            {
                Raise(w["useLanguageCheck"], "OnClick", EventArgs.Empty);
                Assert.Equal("en", w.Form.ModLanguage);
            }
            // A language chosen in the box takes the place of the one given.
            using (var w = new Window("th", "de"))
            {
                w.OfferLanguages();
                w.LanguageBox.SelectedIndex = 0;
                Raise(w.LanguageBox, "OnKeyDown", new KeyEventArgs(Keys.Enter));
                Assert.Equal("en", w.Form.ModLanguage);
            }
            using (var w = new Window("th", "not a code!")) Assert.Equal("th", w.Form.ModLanguage);
            using (var w = new Window("th")) Assert.Equal("th", w.Form.ModLanguage);
        }

        /// <summary>
        /// The box and the events name the language the mod will really speak: the one given on the command line, English
        /// when it has no file, and the setup's own once the player presses the box.
        /// </summary>
        [Fact]
        public void TheWindowNamesTheLanguageTheModWillSpeak()
        {
            string game = TestPaths.NewTempDir();
            try
            {
                string langs = Path.Combine(game, ModInstaller.ModFolder, "Languages");
                Directory.CreateDirectory(langs);
                File.Copy(TestPaths.Thai, Path.Combine(langs, "th.txt"));
                var installed = new ModInstaller(game);
                using (var w = new Window("en", "de"))
                {
                    Control box = w["useLanguageCheck"];
                    Assert.Equal("Use the language given at the start, de, for the &mod in the game", box.Text);
                    Assert.Equal("The mod has no language file named de, so it will speak English in the game until there is one.", w.Form.ModLanguageText(installed));
                    Raise(box, "OnClick", EventArgs.Empty);
                    Assert.Equal("Use the setup language for the &mod in the game", box.Text);
                    Assert.Equal("The mod will speak en in the game.", w.Form.ModLanguageText(installed));
                }
                using (var w = new Window("en", "th"))
                {
                    w.OfferLanguages();
                    Assert.Equal("The mod will speak ไทย (Thai) in the game.", w.Form.ModLanguageText(installed));
                }
                using (var w = new Window("th", "th")) Assert.Equal(SetupText.T("use_language", null), w["useLanguageCheck"].Text);
                using (var w = new Window("en", "auto")) Assert.StartsWith("In the game the mod will use the language of Windows", w.Form.ModLanguageText(installed));
            }
            finally
            {
                Directory.Delete(game, true);
            }
        }

        /// <summary>Tab goes from the language box down through the check boxes and the events to the buttons, row by row.</summary>
        [Fact]
        public void TabGoesThroughTheWindowFromTopToBottom()
        {
            using (var w = new Window())
            {
                var order = new List<string>();
                for (Control c = w.Form.GetNextControl(null, true); c != null; c = w.Form.GetNextControl(c, true))
                {
                    if (c.TabStop) order.Add(c.Name);
                }
                Assert.Equal(TabOrder, order);
                // The progress bar is only looked at; Tab skips it.
                Assert.False(w["progress"].TabStop);
            }
        }

        /// <summary>Alt+L and Alt+E (the labels' letters) land on the box each label names.</summary>
        [Fact]
        public void EachLabelLeadsToTheBoxItNames()
        {
            using (var w = new Window())
            {
                Assert.Same(w.LanguageBox, w.Form.GetNextControl(w["languageLabel"], true));
                Assert.Same(w.Events, w.Form.GetNextControl(w["eventsLabel"], true));
            }
        }

        /// <summary>
        /// The events are read out through a label after every other control of the window: there it names no control
        /// for a screen reader, and Tab never reaches it.
        /// </summary>
        [Fact]
        public void TheEventsAreReadOutThroughTheLastControlOfTheWindow()
        {
            using (var w = new Window())
            {
                Control last = w.Form.Controls[w.Form.Controls.Count - 1];
                Assert.Same(w.Events.Live, last);
                Assert.Equal("eventsLive", last.Name);
                Assert.False(last.TabStop);
                Assert.Equal(System.Drawing.Size.Empty, last.Size);
            }
        }

        /// <summary>When the window opens, the focus is on the events, where the setup says what it found.</summary>
        [Fact]
        public void TheEventsHaveTheFocusFirst()
        {
            using (var w = new Window())
            {
                Assert.Same(w.Events, w.Form.ActiveControl);
            }
        }

        /// <summary>Every control a player can reach has a name a screen reader says.</summary>
        [Fact]
        public void EveryControlHasANameForScreenReaders()
        {
            using (var w = new Window())
            {
                foreach (string name in TabOrder.Concat(new[] { "progress" }))
                {
                    Control c = w[name];
                    string spoken = c.AccessibleName ?? c.Text.Replace("&", string.Empty);
                    Assert.False(string.IsNullOrWhiteSpace(spoken), name + " has no name");
                }
                Assert.Equal("Setup language", w.LanguageBox.AccessibleName);
                Assert.Equal("Events", w.Events.AccessibleName);
                Assert.Equal("Download progress", w["progress"].AccessibleName);
                Assert.Equal("Use the setup language for the &mod in the game", w["useLanguageCheck"].Text);
                Assert.Equal("&Start Chainsaw Warrior after installing", w["startGameCheck"].Text);
            }
        }

        /// <summary>
        /// Where a name alone does not say enough, the screen reader also reads a description: how the language box is
        /// used, when the check boxes act, what the events box does, and where Start and Read me lead.
        /// </summary>
        [Fact]
        public void ControlsWhoseNameIsNotEnoughExplainThemselves()
        {
            using (var w = new Window())
            {
                foreach (string name in new[] { "languageBox", "useLanguageCheck", "startGameCheck", "events", "startButton", "readmeButton" })
                {
                    Assert.False(string.IsNullOrWhiteSpace(w[name].AccessibleDescription), name + " has no description");
                }
                Assert.Contains("Enter", w.LanguageBox.AccessibleDescription);
                Assert.Contains("install", w["useLanguageCheck"].AccessibleDescription);
                Assert.Contains("After installing", w["startGameCheck"].AccessibleDescription);
                Assert.Contains("read out", w.Events.AccessibleDescription);
            }
        }

        /// <summary>The descriptions come in the setup's language too.</summary>
        [Fact]
        public void TheDescriptionsAreTranslated()
        {
            using (var w = new Window("th"))
            {
                Assert.Equal("เลือกภาษาด้วยปุ่มลูกศร แล้วกด Enter เพื่อเปลี่ยนภาษาของโปรแกรมติดตั้ง", w.LanguageBox.AccessibleDescription);
                Assert.Equal("ตรวจ&หาอัปเดต", w["checkButton"].Text);
            }
        }

        /// <summary>
        /// Going through the languages with the arrow keys only reads their names; the window switches language when
        /// Enter is pressed (the old box re-translated the whole window and added an event on every arrow press).
        /// </summary>
        [Fact]
        public void ArrowKeysInTheLanguageBoxDoNotSwitchTheLanguageButEnterDoes()
        {
            using (var w = new Window("th"))
            {
                w.OfferLanguages();
                string thaiInstall = w["installButton"].Text;
                Assert.Equal("&ติดตั้งหรืออัปเดต", thaiInstall);

                w.LanguageBox.SelectedIndex = 0;
                Assert.Equal("th", SetupText.Current);
                Assert.Equal(thaiInstall, w["installButton"].Text);
                Assert.Empty(w.Events.Entries);

                Raise(w.LanguageBox, "OnKeyDown", new KeyEventArgs(Keys.Enter));
                Assert.Equal("en", SetupText.Current);
                Assert.Equal("&Install or update", w["installButton"].Text);
                Assert.Equal(new[] { "Setup language: English." }, w.Events.Entries);

                // Enter on the language in use changes nothing and says nothing again.
                Raise(w.LanguageBox, "OnKeyDown", new KeyEventArgs(Keys.Enter));
                Assert.Single(w.Events.Entries);
            }
        }

        /// <summary>
        /// Leaving the box (Tab), pressing a button with its Alt key while in the box (the box is validated first), and
        /// closing the box's open list also switch to the language chosen in it.
        /// </summary>
        [Theory]
        [InlineData("OnLeave")]
        [InlineData("OnValidated")]
        [InlineData("OnDropDownClosed")]
        public void LeavingTheLanguageBoxOrClosingItsListSwitchesTheLanguage(string how)
        {
            using (var w = new Window("th"))
            {
                w.OfferLanguages();
                w.LanguageBox.SelectedIndex = 0;
                Assert.Equal("th", SetupText.Current);
                Raise(w.LanguageBox, how, EventArgs.Empty);
                Assert.Equal("en", SetupText.Current);
                Assert.Equal("&Install or update", w["installButton"].Text);
                Assert.Equal(new[] { "Setup language: English." }, w.Events.Entries);
            }
        }

        /// <summary>A language whose file has gone is not half applied: the box shows the language in use again.</summary>
        [Fact]
        public void ALanguageWithoutAFileLeavesTheWindowAsItWas()
        {
            using (var w = new Window())
            {
                w.OfferLanguages();
                w.LanguageBox.Items.Add(new SetupText.Choice { Code = "zz", Name = "Gone" });
                w.LanguageBox.SelectedIndex = 2;
                Raise(w.LanguageBox, "OnKeyDown", new KeyEventArgs(Keys.Enter));
                Assert.Equal("en", SetupText.Current);
                Assert.Equal("en", ((SetupText.Choice)w.LanguageBox.SelectedItem).Code);
                Assert.Empty(w.Events.Entries);
            }
        }

        /// <summary>
        /// Install or update goes straight on when it installs the same or a newer version, or the first one; only an
        /// older version over a newer one asks first (that question is a message box, checked by hand).
        /// </summary>
        [Fact]
        public void InstallingAsksNothingUnlessAnOlderVersionWouldReplaceANewerOne()
        {
            using (var w = new Window())
            {
                MethodInfo mayInstall = typeof(MainForm).GetMethod("MayInstall", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(mayInstall);
                Assert.True((bool)mayInstall.Invoke(w.Form, new object[] { null, new Version(0, 3, 8) }));
                Assert.True((bool)mayInstall.Invoke(w.Form, new object[] { new Version(0, 3, 7), new Version(0, 3, 8) }));
                Assert.True((bool)mayInstall.Invoke(w.Form, new object[] { new Version(0, 3, 8), new Version(0, 3, 8, 0) }));
                Assert.Empty(w.Events.Entries);
            }
        }

        /// <summary>
        /// Close, Escape or Alt+F4 while the mod's files are being written does not stop the setup halfway; it says to
        /// wait. Windows shutting down is not held up, and an idle window closes at once.
        /// </summary>
        [Fact]
        public void TheWindowStaysOpenWhileTheModsFilesAreWritten()
        {
            using (var w = new Window())
            {
                FieldInfo stage = typeof(MainForm).GetField("stage", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(stage);
                stage.SetValue(w.Form, Enum.Parse(stage.FieldType, "Writing"));

                var closing = new FormClosingEventArgs(CloseReason.UserClosing, false);
                Raise(w.Form, "OnFormClosing", closing);
                Assert.True(closing.Cancel);
                Assert.Equal(new[] { "Please wait: the mod's files are being written. The setup can be closed in a few seconds." }, w.Events.Entries);

                var shutdown = new FormClosingEventArgs(CloseReason.WindowsShutDown, false);
                Raise(w.Form, "OnFormClosing", shutdown);
                Assert.False(shutdown.Cancel);

                stage.SetValue(w.Form, Enum.Parse(stage.FieldType, "None"));
                var idle = new FormClosingEventArgs(CloseReason.UserClosing, false);
                Raise(w.Form, "OnFormClosing", idle);
                Assert.False(idle.Cancel);
            }
        }

        /// <summary>A window closed during a download deletes the half-written file: nothing after the download runs any more.</summary>
        [Fact]
        public void ClosingTheWindowDuringADownloadLeavesNoFileBehind()
        {
            // Takes the connection and never answers, so the download is still under way when the window closes.
            var server = new TcpListener(IPAddress.Loopback, 0);
            server.Start();
            try
            {
                using (var w = new Window())
                {
                    string name = "closed-" + Guid.NewGuid().ToString("N") + ".zip";
                    var github = (GitHubClient)typeof(MainForm).GetField("github", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(w.Form);
                    Task<string> download = github.DownloadAsync(new ReleaseAsset { Name = name, Url = "http://127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port + "/" + name }, null);
                    Assert.Single(Directory.GetFiles(Path.GetTempPath(), "CWAccess-*-" + name));
                    Assert.False(download.IsCompleted);

                    FieldInfo stage = typeof(MainForm).GetField("stage", BindingFlags.Instance | BindingFlags.NonPublic);
                    stage.SetValue(w.Form, Enum.Parse(stage.FieldType, "Downloading"));
                    Raise(w.Form, "OnFormClosed", new FormClosedEventArgs(CloseReason.UserClosing));
                    Assert.Empty(Directory.GetFiles(Path.GetTempPath(), "CWAccess-*-" + name));
                }
            }
            finally
            {
                server.Stop();
            }
        }
    }
}
