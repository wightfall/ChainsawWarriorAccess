using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CWAccess.Installer
{
    /// <summary>
    /// The setup / updater window, built from standard Windows controls so screen readers read it: the setup
    /// language, two check boxes, a box of everything that happens (one event per line, focused at start; each new
    /// event is read out without moving the reader's cursor), and buttons with Alt shortcuts. Updates show their notes
    /// in UpdateDialog.
    /// </summary>
    public sealed class MainForm : Form
    {
        /// <summary>What an install is doing: closing the window may stop a download, never the writing of files.</summary>
        private enum InstallStage
        {
            None,
            Downloading,
            Writing,
        }

        private readonly Label languageLabel = new Label();
        private readonly ComboBox languageBox = new ComboBox();
        private readonly CheckBox useLanguageCheck = new CheckBox();
        private readonly CheckBox startGameCheck = new CheckBox();
        private readonly Label eventsLabel = new Label();
        private readonly StatusBox events = new StatusBox();
        private readonly ProgressBar progress = new ProgressBar();
        private readonly Button installButton = new Button();
        private readonly Button checkButton = new Button();
        private readonly Button folderButton = new Button();
        private readonly Button startButton = new Button();
        private readonly Button uninstallButton = new Button();
        private readonly Button readmeButton = new Button();
        private readonly Button closeButton = new Button();
        private readonly GitHubClient github = new GitHubClient();
        private readonly Options options;

        private string gameDir;
        private Release latest;
        private bool busy;
        private bool filling;
        private InstallStage stage;

        // The language given with --mod-language ("auto" too), for the mod in the game; null once the player chooses one
        // in the window, and when none (or no language code) was given: then the mod gets the setup's language.
        private string givenLanguage;

        public static Version OwnVersion => Versions.Normalize(Assembly.GetExecutingAssembly().GetName().Version);

        public static bool HasPayload => Assembly.GetExecutingAssembly().GetManifestResourceInfo("payload.zip") != null;

        public MainForm(Options options)
        {
            this.options = options;
            Font = new Font("Segoe UI", 10f);
            ClientSize = new Size(680, 560);
            MinimumSize = new Size(600, 520);
            StartPosition = FormStartPosition.CenterScreen;

            languageLabel.AutoSize = true;
            languageLabel.Location = new Point(12, 16);
            languageBox.DropDownStyle = ComboBoxStyle.DropDownList;
            languageBox.SetBounds(220, 12, 448, 30);
            languageBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            // The language is applied when it is chosen, not on every arrow press: each change re-translates the whole
            // window and is read out.
            languageBox.KeyDown += OnLanguageKeyDown;
            languageBox.DropDownClosed += OnLanguageListClosed;
            languageBox.Leave += (s, e) => ApplyChosenLanguage();
            languageBox.Validated += (s, e) => ApplyChosenLanguage();

            useLanguageCheck.SetBounds(12, 50, 656, 28);
            useLanguageCheck.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            useLanguageCheck.Checked = options.ModLanguage != null;
            givenLanguage = ModInstaller.IsLanguageCode(options.ModLanguage) ? options.ModLanguage : null;
            // Pressed by the player it means the setup's language, and says so again.
            useLanguageCheck.Click += (s, e) =>
            {
                if (givenLanguage == null) return;
                givenLanguage = null;
                ApplyTexts();
            };
            startGameCheck.SetBounds(12, 80, 656, 28);
            startGameCheck.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            startGameCheck.Checked = options.StartGame;

            eventsLabel.AutoSize = true;
            eventsLabel.Location = new Point(12, 116);
            events.SetBounds(12, 140, 656, 250);
            events.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            progress.SetBounds(12, 396, 656, 18);
            progress.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            progress.Visible = false;
            // Only looked at (screen readers report its changes); Tab passes it by.
            progress.TabStop = false;

            int tab = 0;
            foreach (Control c in new Control[] { languageLabel, languageBox, useLanguageCheck, startGameCheck, eventsLabel, events }) c.TabIndex = tab++;
            int x = 12, y = 424;
            AddButton(installButton, ref x, y, ref tab, OnInstall);
            AddButton(checkButton, ref x, y, ref tab, OnCheck);
            AddButton(folderButton, ref x, y, ref tab, OnChooseFolder);
            x = 12;
            y += 46;
            AddButton(startButton, ref x, y, ref tab, OnStartGame);
            AddButton(uninstallButton, ref x, y, ref tab, OnUninstall);
            AddButton(readmeButton, ref x, y, ref tab, OnReadme);
            closeButton.SetBounds(12, 516, 214, 36);
            closeButton.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            closeButton.TabIndex = tab;
            closeButton.Click += (s, e) => Close();
            Controls.Add(closeButton);
            CancelButton = closeButton;

            Controls.AddRange(new Control[] { languageLabel, languageBox, useLanguageCheck, startGameCheck, eventsLabel, events, progress });
            // Last of all: the label the events are read out through (StatusBox.Live).
            Controls.Add(events.Live);
            // The names are the controls' automation ids, which tests and UI Automation tools find them by.
            languageLabel.Name = "languageLabel";
            languageBox.Name = "languageBox";
            useLanguageCheck.Name = "useLanguageCheck";
            startGameCheck.Name = "startGameCheck";
            eventsLabel.Name = "eventsLabel";
            events.Name = "events";
            events.Live.Name = "eventsLive";
            progress.Name = "progress";
            installButton.Name = "installButton";
            checkButton.Name = "checkButton";
            folderButton.Name = "folderButton";
            startButton.Name = "startButton";
            uninstallButton.Name = "uninstallButton";
            readmeButton.Name = "readmeButton";
            closeButton.Name = "closeButton";
            // The events box has the focus from the start, so the window does not first focus the language box.
            ActiveControl = events;
            ApplyTexts();
            Shown += async (s, e) => await StartAsync();
        }

        private void AddButton(Button b, ref int x, int y, ref int tab, EventHandler click)
        {
            b.SetBounds(x, y, 214, 40);
            b.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            b.TabIndex = tab++;
            b.Click += click;
            Controls.Add(b);
            x += 224;
        }

        private void ApplyTexts()
        {
            Text = SetupText.F("title", "Chainsaw Warrior Access Setup {0}", Versions.Show(OwnVersion));
            languageLabel.Text = SetupText.T("language_label", "Setup &language:");
            languageBox.AccessibleName = SetupText.T("language", "Setup language");
            languageBox.AccessibleDescription = SetupText.T("language_desc", "Choose a language with the arrow keys, then press Enter to switch the setup to it.");
            // The check boxes act only when the mod is installed or updated; their descriptions say so.
            useLanguageCheck.Text = string.Equals(ModLanguage, SetupText.Current, StringComparison.OrdinalIgnoreCase)
                ? SetupText.T("use_language", "Use the setup language for the &mod in the game")
                : SetupText.F("use_given_language", "Use the language given at the start, {0}, for the &mod in the game", ModLanguage);
            useLanguageCheck.AccessibleDescription = SetupText.T("use_language_desc", "Set when you install or update. F2 in the game changes it later.");
            startGameCheck.Text = SetupText.T("start_check", "&Start Chainsaw Warrior after installing");
            startGameCheck.AccessibleDescription = SetupText.T("start_check_desc", "After installing, the setup closes, starts the game through Steam and presses Play in its settings window.");
            eventsLabel.Text = SetupText.T("events_label", "&Events (newest last):");
            events.AccessibleName = SetupText.T("events", "Events");
            events.AccessibleDescription = SetupText.T("events_desc", "Each new event is read out when it is added. Read them all with the arrow keys; the newest is last.");
            progress.AccessibleName = SetupText.T("progress", "Download progress");
            installButton.Text = SetupText.T("btn_install", "&Install or update");
            checkButton.Text = SetupText.T("btn_check", "&Check for updates");
            folderButton.Text = SetupText.T("btn_folder", "Choose game &folder");
            startButton.Text = SetupText.T("btn_start", "Start the &game now");
            startButton.AccessibleDescription = SetupText.T("btn_start_desc", "Starts the game through Steam and presses Play in its settings window.");
            uninstallButton.Text = SetupText.T("btn_uninstall", "&Uninstall");
            readmeButton.Text = SetupText.T("btn_readme", "&Read me");
            readmeButton.AccessibleDescription = SetupText.T("btn_readme_desc", "Opens the mod's read me in Notepad, or on GitHub when the mod is not installed.");
            closeButton.Text = SetupText.T("btn_close", "Cl&ose");
        }

        // ------------------------------------------------------------------ events list

        /// <summary>Adds a line to the events box (newest last) and has it read out; the reader's cursor stays where it is.</summary>
        private void Event(string text)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(Event), text);
                return;
            }
            events.AppendLine(text);
        }

        private void UpdateButtons()
        {
            bool game = gameDir != null;
            installButton.Enabled = game && !busy;
            // Leftovers count too (a mod folder, the loader or a backup without a working install), so they can be removed.
            uninstallButton.Enabled = game && !busy && Installer.HasModFiles;
            startButton.Enabled = game && !busy;
            checkButton.Enabled = folderButton.Enabled = !busy;
        }

        /// <summary>The Language setting an install writes for the mod: the one given with --mod-language, else the setup's.</summary>
        public string ModLanguage => givenLanguage ?? SetupText.Current;

        /// <summary>What the installed mod will speak in the game with that setting, as the events say it.</summary>
        public string ModLanguageText(ModInstaller installed)
        {
            if (string.Equals(ModLanguage, "auto", StringComparison.OrdinalIgnoreCase))
                return SetupText.T("ev_mod_language_auto", "In the game the mod will use the language of Windows, or English when it has no file for that language.");
            if (!installed.HasLanguage(ModLanguage))
                return SetupText.F("ev_mod_language_missing", "The mod has no language file named {0}, so it will speak English in the game until there is one.", ModLanguage);
            // The language's name, which the box may not show while another one is only chosen in it.
            return SetupText.F("ev_mod_language", "The mod will speak {0} in the game.", (object)ChoiceOf(ModLanguage) ?? ModLanguage);
        }

        private ModInstaller Installer => gameDir != null ? new ModInstaller(gameDir) : null;

        private void FillLanguages()
        {
            filling = true;
            try
            {
                languageBox.Items.Clear();
                foreach (SetupText.Choice c in SetupText.Available(gameDir))
                {
                    languageBox.Items.Add(c);
                }
                SelectCurrentLanguage();
            }
            finally
            {
                filling = false;
            }
        }

        /// <summary>Shows the language in use in the box (codes from the command line may differ in case).</summary>
        private void SelectCurrentLanguage()
        {
            SetupText.Choice current = CurrentChoice();
            if (current != null) languageBox.SelectedItem = current;
            else if (languageBox.Items.Count > 0) languageBox.SelectedIndex = 0;
        }

        private SetupText.Choice CurrentChoice()
        {
            return ChoiceOf(SetupText.Current);
        }

        private SetupText.Choice ChoiceOf(string code)
        {
            foreach (object o in languageBox.Items)
            {
                if (o is SetupText.Choice c && string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase)) return c;
            }
            return null;
        }

        private void OnLanguageKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter || e.Alt || e.Control) return;
            ApplyChosenLanguage();
            // A closed box has no use for Enter (Windows would beep); an open list still needs it to close.
            if (!languageBox.DroppedDown) e.SuppressKeyPress = true;
        }

        private void OnLanguageListClosed(object sender, EventArgs e)
        {
            // The box takes the clicked item after the list has closed: look at it once that is done.
            if (IsHandleCreated) BeginInvoke(new Action(ApplyChosenLanguage));
            else ApplyChosenLanguage();
        }

        /// <summary>
        /// Switches the setup to the language chosen in the box: on Enter, when its list closes, and when the box is
        /// left or a button is pressed with its Alt key. Choosing the language in use again does nothing.
        /// </summary>
        private void ApplyChosenLanguage()
        {
            if (filling || IsDisposed || !(languageBox.SelectedItem is SetupText.Choice c)) return;
            if (string.Equals(c.Code, SetupText.Current, StringComparison.OrdinalIgnoreCase)) return;
            if (!SetupText.Use(gameDir, c.Code))
            {
                // No file for it any more: the box shows the language in use again.
                filling = true;
                try
                {
                    SelectCurrentLanguage();
                }
                finally
                {
                    filling = false;
                }
                return;
            }
            givenLanguage = null;
            ApplyTexts();
            SetupLog.CheckLanguage(gameDir, c.Code);
            Event(SetupText.F("ev_language", "Setup language: {0}.", c.Name));
        }

        // ------------------------------------------------------------------ start-up

        private async Task StartAsync()
        {
            try
            {
                ModInstaller.RemoveOldCopies(Application.ExecutablePath);
                gameDir = FindGameFolder();
                try
                {
                    FillLanguages();
                }
                catch (Exception ex)
                {
                    // A language file that cannot be read (open in another program, say) must not stop the setup.
                    SetupLog.Write("Could not list the setup's languages: " + ex.Message);
                }
                events.Focus();
                events.ToTop();
                DescribeState();
                UpdateButtons();
                if (options.Uninstall)
                {
                    // --uninstall without --quiet: the window opens ready to uninstall and asks first, as the button does.
                    if (gameDir == null) Event(SetupText.T("ev_uninstall_no_game", "To uninstall, press Choose game folder, select the game's folder, then press Uninstall."));
                    else if (!Installer.HasModFiles) Event(SetupText.T("ev_nothing_to_uninstall", "There is nothing to uninstall: the mod is not installed in this game folder."));
                    else OnUninstall(this, EventArgs.Empty);
                    return;
                }
                if (options.InstallNow)
                {
                    if (options.Update && !await FindUpdateAsync()) return;
                    await InstallAsync();
                    return;
                }
                if (options.Repair && gameDir != null)
                {
                    // --repair, after the restart as administrator: the question was answered before it.
                    if (!await SetUpAgainAsync()) return;
                    await CheckOnlineAsync(interactive: false);
                    return;
                }
                LoaderState state = gameDir != null ? Installer.CheckLoader() : LoaderState.Off;
                if (state == LoaderState.Gone || state == LoaderState.BootMissing)
                {
                    // A Steam update or "Verify integrity of game files" puts back the game's own Assembly-CSharp.dll and so
                    // removes the call that starts the mod; nothing in the game can notice. The mod's files are still here,
                    // so only the loader is set up again (a full install could replace a newer mod with this setup's one).
                    if (MessageBox.Show(this, SetupText.T("ask_set_up_again", "Chainsaw Warrior no longer starts Chainsaw Warrior Access (Steam updates and Verify integrity of game files remove the mod's loader). Set the mod up again now? Your settings are kept."), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    {
                        if (!await SetUpAgainAsync()) return;
                    }
                    else
                    {
                        Event(SetupText.T("ev_set_up_later", "The mod stays off in the game until it is set up again: run this program again, or press Install or update."));
                    }
                }
                await CheckOnlineAsync(interactive: false);
            }
            catch (Exception ex)
            {
                // This runs from the window's Shown event, where an error would end the setup with Windows' error box.
                SetupLog.Write("Start: " + ex);
                Event(SetupText.F("err_start", "Something went wrong while starting: {0}", ex.Message));
            }
        }

        /// <summary>
        /// Puts the loader back for the installed mod and says how it went. False when the setup was restarted as
        /// administrator to do it: this window is closing then.
        /// </summary>
        private async Task<bool> SetUpAgainAsync()
        {
            ModInstaller inst = Installer;
            SetBusy(true);
            try
            {
                await Task.Run(() => inst.SetUpLoader(Event));
                SetBusy(false);
                Event(SetupText.T("ev_set_up_again", "Chainsaw Warrior Access is set up again. Start the game as usual."));
                return true;
            }
            catch (Exception ex)
            {
                SetBusy(false);
                Event(SetupText.F("err_set_up_again", "Could not set the mod up again: {0}", ex.Message));
                return !(ex is UnauthorizedAccessException && OfferElevation(Options.ForRepair(gameDir, ChosenModLanguage, startGameCheck.Checked)));
            }
        }

        private string FindGameFolder()
        {
            // A folder given with --game is used only when it is a game folder; no other copy of the game is looked for then.
            return ModInstaller.ResolveGameFolder(options.GameDir, Application.ExecutablePath);
        }

        private void DescribeState()
        {
            if (gameDir == null)
            {
                if (options.GameDir != null && options.GameDir.Length == 0) Event(SetupText.T("ev_game_arg_missing", "--game needs the game's folder after it."));
                else if (options.GameDir != null) Event(SetupText.F("ev_game_arg_wrong", "The folder given with --game does not contain CWSteamPC.exe: {0}", options.GameDir));
                Event(SetupText.T("ev_no_game", "Chainsaw Warrior was not found. Press Choose game folder and select the folder that contains CWSteamPC.exe."));
            }
            else
            {
                ModInstaller inst = Installer;
                Event(SetupText.F("ev_game", "Game folder: {0}", gameDir));
                Event(SetupText.F("ev_installed", "Installed mod version: {0}.", Versions.Show(inst.InstalledVersion)));
                switch (inst.CheckLoader())
                {
                    case LoaderState.Gone:
                        Event(SetupText.T("ev_loader_gone", "The game no longer starts the mod: Steam updated the game or checked its files, which removes the mod's loader."));
                        break;
                    case LoaderState.BootMissing:
                        Event(SetupText.T("ev_boot_missing", "CWAccess.Boot.dll is missing from the game's Managed folder, so the game may not work until the mod is set up again or uninstalled."));
                        break;
                    case LoaderState.Unreadable:
                        Event(SetupText.T("ev_game_unreadable", "The game's Assembly-CSharp.dll could not be read. If the game does not start, use Steam's Verify integrity of game files."));
                        break;
                }
            }
            Event(HasPayload
                ? SetupText.F("ev_contains", "This setup contains version {0}.", Versions.Show(OwnVersion))
                : SetupText.F("ev_contains_online", "This setup is version {0}; it downloads the mod from GitHub.", Versions.Show(OwnVersion)));
        }

        // ------------------------------------------------------------------ update check

        /// <summary>
        /// --update, after the restart as administrator: looks up the newest version again, so InstallAsync installs that
        /// one and not the older one built into this setup. False when it cannot be found: then nothing is installed.
        /// </summary>
        private async Task<bool> FindUpdateAsync()
        {
            await LookUpLatestAsync();
            if (latest != null) return true;
            if (gameDir != null) Declined(Installer.InstalledVersion);
            return false;
        }

        /// <summary>Asks GitHub for the newest version (latest; null when there is none or it cannot be reached) and says it.</summary>
        private async Task LookUpLatestAsync()
        {
            SetBusy(true);
            Event(SetupText.T("ev_checking", "Checking GitHub for updates..."));
            try
            {
                latest = await github.GetLatestAsync();
                Event(latest != null ? SetupText.F("ev_latest", "Newest version on GitHub: {0}.", Versions.Show(latest.Version))
                                     : SetupText.T("ev_no_release", "No release is published on GitHub yet."));
            }
            catch (System.Net.WebException ex) when (ex.Response is System.Net.HttpWebResponse r && r.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                latest = null;
                Event(SetupText.T("ev_no_release", "No release is published on GitHub yet."));
            }
            catch (Exception ex)
            {
                latest = null;
                Event(SetupText.F("ev_offline", "Could not reach GitHub: {0}", ex.Message));
            }
            SetBusy(false);
        }

        private async Task CheckOnlineAsync(bool interactive)
        {
            await LookUpLatestAsync();
            if (gameDir == null) return;
            Version installed = Installer.InstalledVersion;
            Version best = Versions.IsNewer(OwnVersion, installed) && HasPayload ? OwnVersion : installed;
            if (latest != null && Versions.IsNewer(latest.Version, best))
            {
                string have = installed == null ? SetupText.T("not_installed_yet", "the mod is not installed yet") : SetupText.F("you_have", "you have {0}", Versions.Show(installed));
                if (UpdateDialog.Ask(this, SetupText.F("upd_available", "Chainsaw Warrior Access {0} is available ({1}).", Versions.Show(latest.Version), have), latest.Body, download: true, installed: installed != null))
                    await InstallAsync();
                else Declined(installed);
            }
            else if (HasPayload && Versions.IsNewer(OwnVersion, installed))
            {
                string body = latest != null && Versions.Normalize(latest.Version) == OwnVersion ? latest.Body : null;
                string have = installed == null ? SetupText.T("not_installed_yet", "the mod is not installed yet") : SetupText.F("you_have", "you have {0}", Versions.Show(installed));
                if (UpdateDialog.Ask(this, SetupText.F("upd_contained", "This setup contains Chainsaw Warrior Access {0} ({1}).", Versions.Show(OwnVersion), have), body, download: false, installed: installed != null))
                    await InstallAsync();
                else Declined(installed);
            }
            else
            {
                Event(installed == null ? SetupText.T("ev_press_install", "The mod is not installed. Press Install or update.")
                                        : SetupText.F("ev_up_to_date", "You have the newest version, {0}.", Versions.Show(installed)));
                if (interactive && installed != null)
                    MessageBox.Show(this, SetupText.F("ev_up_to_date", "You have the newest version, {0}.", Versions.Show(installed)), SetupText.T("no_updates", "No updates"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        /// <summary>No in the update question: an update is postponed, a first install simply not done.</summary>
        private void Declined(Version installed)
        {
            Event(installed != null ? SetupText.T("ev_postponed", "Update postponed. Run this program again any time to install it.")
                                    : SetupText.T("ev_install_later", "The mod was not installed. Press Install or update when you want it."));
        }

        /// <summary>
        /// Install or update would put an older version over a newer one (a newer test build is installed, or this
        /// setup is older than the mod): asks first, No by default. True when installing may go on.
        /// </summary>
        private bool MayInstall(Version installed, Version offered)
        {
            if (!Versions.IsNewer(installed, offered)) return true;
            string ask = SetupText.F("ask_older", "Chainsaw Warrior Access {0} is installed, which is newer than {1}. Install the older version {1} anyway?", Versions.Show(installed), Versions.Show(offered));
            if (MessageBox.Show(this, ask, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes) return true;
            Event(SetupText.F("ev_kept_newer", "Nothing was installed; Chainsaw Warrior Access {0} stays.", Versions.Show(installed)));
            return false;
        }

        // ------------------------------------------------------------------ install

        /// <summary>Whether an install downloads the mod: a newer version is on GitHub, or this setup contains none.</summary>
        private bool InstallsFromGitHub => !HasPayload || (latest != null && Versions.IsNewer(latest.Version, OwnVersion));

        private async Task InstallAsync()
        {
            if (gameDir == null || busy) return;
            while (ModInstaller.GameRunning())
            {
                if (MessageBox.Show(this, SetupText.T("game_running", "Chainsaw Warrior is running. Please close the game, then press Retry."), Text, MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning) != DialogResult.Retry) return;
            }
            ModInstaller inst = Installer;
            string tempZip = null, tempSetup = null;
            SetBusy(true);
            stage = InstallStage.Downloading;
            try
            {
                Stream package;
                Version version;
                Version installed = inst.InstalledVersion;
                bool online = InstallsFromGitHub;
                if (online)
                {
                    if (latest == null) latest = await github.GetLatestAsync();
                    ReleaseAsset zip = latest != null ? latest.Find(AssetKind.Package) : null;
                    if (zip == null) throw new InvalidOperationException(SetupText.T("err_no_package", "No package to download was found on GitHub."));
                    // Only a release signed with the maintainer's key is installed (UpdateSignature).
                    string key = UpdateSignature.BuiltInKey();
                    if (key == null) throw new UpdateVerificationException(SetupText.T("err_no_update_key", "This setup cannot check downloaded updates. Download the newest setup from the releases page instead."));
                    ReleaseAsset sumsAsset = latest.FindNamed(UpdateSignature.SumsName);
                    ReleaseAsset sigAsset = latest.FindNamed(UpdateSignature.SignatureName);
                    if (sumsAsset == null || sigAsset == null) throw new UpdateVerificationException(SetupText.T("err_unsigned", "The newest release on GitHub is not signed, so it was not downloaded. Download it from the releases page instead."));
                    // Asked before anything is downloaded.
                    if (!MayInstall(installed, latest.Version))
                    {
                        SetBusy(false);
                        return;
                    }
                    byte[] sumsFile = await github.DownloadSmallAsync(sumsAsset, UpdateSignature.MaxSmallFile);
                    byte[] sigFile = await github.DownloadSmallAsync(sigAsset, UpdateSignature.MaxSmallFile);
                    if (!UpdateSignature.SignatureValid(sumsFile, sigFile, key)) throw new UpdateVerificationException(SetupText.T("err_bad_signature", "The signature of the newest release on GitHub is not valid, so nothing was installed. Download the release from the releases page instead."));
                    Dictionary<string, string> sums = UpdateSignature.ParseSums(sumsFile);
                    // The tag is not signed: the signed name of the zip must carry the same version.
                    UpdateSignature.CheckVersion(zip.Name, latest.Version);
                    Event(SetupText.F("ev_downloading", "Downloading {0}...", zip.Name));
                    progress.Value = 0;
                    progress.Visible = true;
                    tempZip = await github.DownloadAsync(zip, new Progress<int>(p => progress.Value = Math.Max(0, Math.Min(100, p))));
                    UpdateSignature.CheckFile(sums, zip.Name, tempZip);
                    ReleaseAsset setup = latest.Find(AssetKind.Setup);
                    if (setup != null)
                    {
                        try
                        {
                            tempSetup = await github.DownloadAsync(setup, null);
                        }
                        catch (Exception)
                        {
                            tempSetup = null;
                        }
                        // A setup that downloaded but does not match is not used, and stops the install.
                        if (tempSetup != null)
                        {
                            UpdateSignature.CheckFile(sums, setup.Name, tempSetup);
                            UpdateSignature.CheckVersion(setup.Name, latest.Version);
                        }
                    }
                    if (tempSetup == null)
                    {
                        // The setup is also at the top of the zip, whose checksum was checked above.
                        try
                        {
                            tempSetup = ModInstaller.ExtractSetup(tempZip);
                        }
                        catch (Exception)
                        {
                            tempSetup = null;
                        }
                    }
                    package = File.OpenRead(tempZip);
                    version = latest.Version;
                }
                else
                {
                    if (!MayInstall(installed, OwnVersion))
                    {
                        SetBusy(false);
                        return;
                    }
                    package = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip");
                    version = OwnVersion;
                }
                stage = InstallStage.Writing;
                Event(SetupText.F("ev_installing", "Installing Chainsaw Warrior Access {0}...", Versions.Show(version)));
                using (package)
                {
                    await Task.Run(() => inst.Install(package, Event));
                }
                string updater = inst.InstallUpdaterCopy(tempSetup ?? Application.ExecutablePath);
                Event(SetupText.F("ev_updater", "The setup was copied to {0}. Run it any time to check for updates.", updater));
                if (useLanguageCheck.Checked)
                {
                    inst.WriteLanguage(ModLanguage);
                    Event(ModLanguageText(inst));
                }
                Event(SetupText.F("ev_done", "Chainsaw Warrior Access {0} is installed.", Versions.Show(version)));
                SetBusy(false);
                bool start = startGameCheck.Checked;
                MessageBox.Show(this,
                    SetupText.F("done_message", "Chainsaw Warrior Access {0} is installed.", Versions.Show(version)) + "\n\n" +
                    (start ? SetupText.T("done_start", "The game starts when you close this message. After a few seconds it says \"Chainsaw Warrior Access loaded\". Press F1 in the game for help.")
                           : SetupText.T("done_nostart", "Start Chainsaw Warrior from Steam. In its settings window press Enter (Play). The game then says \"Chainsaw Warrior Access loaded\". Press F1 in the game for help.")),
                    SetupText.T("done_title", "Installation complete"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                if (start) await StartGameAsync(closeAfter: true);
            }
            catch (UnauthorizedAccessException)
            {
                SetBusy(false);
                Event(SetupText.T("err_access", "Windows did not allow writing to the game folder."));
                OfferElevation(Options.ForInstall(gameDir, latest != null && InstallsFromGitHub, ChosenModLanguage, startGameCheck.Checked));
            }
            catch (Exception ex)
            {
                SetBusy(false);
                Event(SetupText.F("err_install", "Installation failed: {0}", ex.Message));
                MessageBox.Show(this, SetupText.F("err_install", "Installation failed: {0}", ex.Message), Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                stage = InstallStage.None;
                progress.Visible = false;
                TryDelete(tempZip);
                TryDelete(tempSetup);
                UpdateButtons();
            }
        }

        /// <summary>The language an install writes for the mod; null while the box is not ticked.</summary>
        private string ChosenModLanguage => useLanguageCheck.Checked ? ModLanguage : null;

        /// <summary>
        /// Offers to start the setup again as administrator with these options (Options.ForInstall, ForRepair or
        /// ForUninstall), to go on with what Windows refused. True when it was started and this window closes.
        /// </summary>
        private bool OfferElevation(string args)
        {
            if (MessageBox.Show(this, SetupText.T("ask_admin", "Restart setup as administrator?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return false;
            try
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, args) { Verb = "runas", UseShellExecute = true });
                Close();
                return true;
            }
            catch (Exception ex)
            {
                Event(SetupText.F("err_admin", "Could not restart as administrator: {0}", ex.Message));
                return false;
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (path != null && File.Exists(path)) File.Delete(path);
            }
            catch (Exception)
            {
                // A temporary file; Windows cleans the folder eventually.
            }
        }

        private void SetBusy(bool value)
        {
            busy = value;
            if (!value) stage = InstallStage.None;
            UseWaitCursor = value;
            // A button switched off while it has the focus passes the focus on to the next button that still works
            // (Read me). The events box, where the progress is written and read out, is the better place to wait.
            if (value && ActiveControl is Button b && b != readmeButton && b != closeButton) events.Focus();
            UpdateButtons();
        }

        /// <summary>
        /// Close, Escape and Alt+F4 during an install: a download may be stopped after a question; while the files are
        /// written the window stays open (it takes seconds), because stopping then would leave the game half changed.
        /// </summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && stage == InstallStage.Downloading)
            {
                if (MessageBox.Show(this, SetupText.T("ask_stop_download", "The mod is still being downloaded. Stop the download and close the setup?"), Text,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                {
                    e.Cancel = true;
                }
            }
            // Also after the question: the download may have finished while it was open.
            if (e.CloseReason == CloseReason.UserClosing && !e.Cancel && stage == InstallStage.Writing)
            {
                e.Cancel = true;
                Event(SetupText.T("ev_wait_writing", "Please wait: the mod's files are being written. The setup can be closed in a few seconds."));
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (stage == InstallStage.Downloading) github.StopDownloads();
            base.OnFormClosed(e);
        }

        // ------------------------------------------------------------------ buttons

        private async void OnInstall(object sender, EventArgs e)
        {
            // A language chosen in the box but not applied yet is the one the mod gets.
            ApplyChosenLanguage();
            await InstallAsync();
        }

        private async void OnCheck(object sender, EventArgs e)
        {
            await CheckOnlineAsync(interactive: true);
        }

        private async void OnStartGame(object sender, EventArgs e)
        {
            await StartGameAsync(closeAfter: false);
        }

        private async Task StartGameAsync(bool closeAfter)
        {
            Event(SetupText.T("ev_starting", "Starting Chainsaw Warrior through Steam..."));
            SetBusy(true);
            bool pressed;
            try
            {
                pressed = await Task.Run(() => ModInstaller.StartGame(pressPlay: true));
            }
            catch (Exception ex)
            {
                // Windows has no program for Steam's links, or could not start it. The window stays open to say so.
                SetupLog.Write("Start the game: " + ex);
                Event(SetupText.F("err_start_game", "The game could not be started through Steam: {0}", ex.Message));
                return;
            }
            finally
            {
                SetBusy(false);
            }
            Event(pressed ? SetupText.T("ev_play_pressed", "Pressed Play in the game's settings window. The game is starting.")
                          : SetupText.T("ev_play_not_found", "The game's settings window did not appear; if it does, press Enter for Play."));
            if (closeAfter) Close();
        }

        private void OnChooseFolder(object sender, EventArgs e)
        {
            using (var dlg = new FolderBrowserDialog { Description = SetupText.T("folder_desc", "Select the Chainsaw Warrior folder (it contains CWSteamPC.exe)"), ShowNewFolderButton = false })
            {
                if (gameDir != null) dlg.SelectedPath = gameDir;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (!ModInstaller.IsGameFolder(dlg.SelectedPath))
                {
                    Event(SetupText.T("err_not_game", "That folder does not contain CWSteamPC.exe."));
                    return;
                }
                gameDir = dlg.SelectedPath;
                FillLanguages();
                DescribeState();
                UpdateButtons();
            }
        }

        private void OnUninstall(object sender, EventArgs e)
        {
            if (gameDir == null) return;
            if (ModInstaller.GameRunning())
            {
                Event(SetupText.T("close_game_first", "Please close Chainsaw Warrior first."));
                return;
            }
            if (MessageBox.Show(this, SetupText.T("ask_uninstall", "Remove Chainsaw Warrior Access from the game?"), SetupText.T("btn_uninstall_title", "Uninstall"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            bool keep = MessageBox.Show(this, SetupText.T("ask_keep_settings", "Keep your mod settings for a later install?"), SetupText.T("btn_uninstall_title", "Uninstall"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
            try
            {
                Installer.Uninstall(keep, Event);
            }
            catch (UnauthorizedAccessException ex)
            {
                // As for an install: Windows did not allow changing the game folder, so the setup can ask for more rights.
                Event(SetupText.F("err_uninstall", "Uninstall failed: {0}", ex.Message));
                OfferElevation(Options.ForUninstall(gameDir));
            }
            catch (Exception ex)
            {
                Event(SetupText.F("err_uninstall", "Uninstall failed: {0}", ex.Message));
            }
            UpdateButtons();
        }

        private void OnReadme(object sender, EventArgs e)
        {
            string local = gameDir != null ? Path.Combine(gameDir, ModInstaller.ModFolder, "CWAccess-README.md") : null;
            try
            {
                if (local != null && File.Exists(local)) Process.Start(new ProcessStartInfo("notepad.exe", "\"" + local + "\""));
                else Process.Start(new ProcessStartInfo("https://github.com/" + GitHubClient.Owner + "/" + GitHubClient.Repo + "#readme") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Event(SetupText.F("err_readme", "Could not open the read me: {0}", ex.Message));
            }
        }
    }
}
