using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace CWAccess.Installer
{
    /// <summary>
    /// Command line: [--install] [--update] [--repair] [--uninstall] [--quiet] [--force] [--game "folder"] [--mod-language code] [--start-game], each also
    /// written /install or -install (and --quiet as /s, -s or --s), in any case. README, "How the setup works", lists them.
    /// --quiet works without a window: installs the built-in package (or uninstalls with --uninstall).
    /// </summary>
    public sealed class Options
    {
        public bool InstallNow;

        /// <summary>
        /// --update: as --install, but the window looks on GitHub for a newer version first and installs that one. The
        /// setup restarts itself with it as administrator, so an update stays an update. Quiet mode does not look online.
        /// </summary>
        public bool Update;

        /// <summary>
        /// --repair: only the loader is set up again for the mod that is installed; its files and version stay. The setup
        /// restarts itself with it as administrator when that is what Windows refused.
        /// </summary>
        public bool Repair;

        public bool Uninstall;
        public bool Quiet;
        public bool StartGame;

        /// <summary>--force: quiet mode may put its version over a newer one that is installed.</summary>
        public bool Force;

        /// <summary>The folder given with --game: empty when --game came without one (then no game folder is used).</summary>
        public string GameDir;

        public string ModLanguage;

        public static Options Parse(string[] args)
        {
            var o = new Options();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                // Windows style "/install" and "-install" mean the same as "--install".
                if (a.StartsWith("/")) a = "--" + a.Substring(1);
                else if (a.StartsWith("-") && !a.StartsWith("--") && a.Length > 2) a = "-" + a;
                if (a == "--install") o.InstallNow = true;
                else if (a == "--update") o.InstallNow = o.Update = true;
                else if (a == "--repair") o.Repair = true;
                else if (a == "--uninstall") o.Uninstall = true;
                else if (a == "--quiet" || a == "--s" || a == "-s") o.Quiet = true;
                else if (a == "--start-game") o.StartGame = true;
                else if (a == "--force") o.Force = true;
                // A --game without its folder must not turn into "find the game": quiet mode would patch another copy.
                else if (a == "--game")
                {
                    string folder = i + 1 < args.Length ? args[++i].TrimStart('"') : string.Empty;
                    // "D:\Games\CW\" typed like that: Windows takes the \" as a quote in the name and goes on to the next
                    // one, so the options after the folder come along with it. No folder has a quote in its name: it ends
                    // there, and the rest is read as the options it is.
                    int quote = folder.IndexOf('"');
                    if (quote >= 0)
                    {
                        var all = new List<string>(args);
                        all.InsertRange(i + 1, folder.Substring(quote + 1).Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
                        args = all.ToArray();
                        folder = folder.Substring(0, quote);
                    }
                    o.GameDir = folder;
                }
                else if (a == "--mod-language" && i + 1 < args.Length) o.ModLanguage = args[++i].Trim('"');
            }
            return o;
        }

        /// <summary>The options that go on with an install as administrator: update, a newer version from GitHub was being installed.</summary>
        public static string ForInstall(string gameDir, bool update, string modLanguage, bool startGame)
        {
            return (update ? "--update" : "--install") + Choices(gameDir, modLanguage, startGame);
        }

        /// <summary>
        /// The options that go on as administrator with setting up only the loader. The choices of the window go along, for
        /// an update installed in it afterwards.
        /// </summary>
        public static string ForRepair(string gameDir, string modLanguage, bool startGame)
        {
            return "--repair" + Choices(gameDir, modLanguage, startGame);
        }

        private static string Choices(string gameDir, string modLanguage, bool startGame)
        {
            return " --game " + Quote(gameDir)
                   + (modLanguage != null ? " --mod-language " + modLanguage : string.Empty)
                   + (startGame ? " --start-game" : string.Empty);
        }

        /// <summary>The options that go on with an uninstall as administrator.</summary>
        public static string ForUninstall(string gameDir)
        {
            return "--uninstall --game " + Quote(gameDir);
        }

        /// <summary>
        /// One argument for a command line, quoted as Windows reads it back: backslashes before the closing quote are
        /// doubled ("D:\Games\CW\" would otherwise end in \" and swallow the quote and every option after it).
        /// </summary>
        public static string Quote(string arg)
        {
            var sb = new System.Text.StringBuilder("\"");
            int backslashes = 0;
            foreach (char c in arg ?? string.Empty)
            {
                if (c == '\\')
                {
                    backslashes++;
                    continue;
                }
                // Backslashes before a quote are doubled, and the quote escaped.
                sb.Append('\\', c == '"' ? backslashes * 2 + 1 : backslashes);
                backslashes = 0;
                sb.Append(c);
            }
            sb.Append('\\', backslashes * 2);
            return sb.Append('"').ToString();
        }
    }

    /// <summary>The exit codes of quiet mode (README, "How the setup works", lists them).</summary>
    public static class ExitCode
    {
        /// <summary>Done, also when there was nothing to uninstall.</summary>
        public const int Done = 0;

        /// <summary>Any other error: the reason is printed and in the setup log.</summary>
        public const int Failed = 1;

        /// <summary>The game was not found, or the --game folder has no CWSteamPC.exe.</summary>
        public const int NoGame = 2;

        /// <summary>The game is running.</summary>
        public const int GameRunning = 3;

        /// <summary>Nothing to install: no built-in package, and the mod's files are not in the game folder.</summary>
        public const int NoPackage = 4;

        /// <summary>Windows did not allow writing to the game folder: run the setup as administrator.</summary>
        public const int AccessDenied = 5;

        /// <summary>A newer version of the mod is installed than the one built into the setup (--force installs it anyway).</summary>
        public const int NewerInstalled = 6;
    }

    /// <summary>
    /// What quiet mode uses besides the game folder: finding the game, whether it runs, the built-in package, this
    /// program's file, Steam and the output. Tests replace them, so quiet mode runs on a fake game folder in a temporary
    /// folder and never finds, patches or starts the real game.
    /// </summary>
    public sealed class QuietHost
    {
        public Func<IEnumerable<string>, string> FindGame = extra => ModInstaller.FindGame(extra);
        public Func<bool> GameRunning = ModInstaller.GameRunning;
        public Func<Stream> OpenPackage = () => typeof(QuietHost).Assembly.GetManifestResourceStream("payload.zip");
        public string SetupPath = Application.ExecutablePath;
        public Func<bool, bool> StartGame = ModInstaller.StartGame;
        public Func<Version> OwnVersion = () => Versions.Normalize(Assembly.GetExecutingAssembly().GetName().Version);
        public Action<string> Print = Console.WriteLine;
    }

    /// <summary>
    /// The setup without a window (--quiet): installs or updates from the built-in package, or uninstalls with
    /// --uninstall (the player's settings are kept). Its lines are in English, printed and written to the setup log.
    /// </summary>
    public static class QuietMode
    {
        public static int Run(Options o, QuietHost host)
        {
            Action<string> say = line =>
            {
                SetupLog.Write(line);
                try
                {
                    host.Print(line);
                }
                catch (Exception)
                {
                    // No console to print to: the log has the line.
                }
            };
            try
            {
                string game = ModInstaller.ResolveGameFolder(o.GameDir, host.SetupPath, host.FindGame);
                if (game == null)
                {
                    say(o.GameDir == null ? "Chainsaw Warrior was not found. Give its folder with --game \"folder\"."
                        : o.GameDir.Length == 0 ? "--game needs the game's folder after it. Nothing was changed."
                        : "Not a Chainsaw Warrior folder (it has no " + ModInstaller.GameExe + "): " + o.GameDir + ". Nothing was changed.");
                    return ExitCode.NoGame;
                }
                if (host.GameRunning())
                {
                    say("Chainsaw Warrior is running. Close it, then run the setup again.");
                    return ExitCode.GameRunning;
                }
                say("Game folder: " + game);
                var inst = new ModInstaller(game) { RunningProgram = host.SetupPath };
                if (o.Uninstall)
                {
                    if (inst.HasModFiles) inst.Uninstall(keepSettings: true, report: say);
                    else say("Nothing to uninstall: the mod is not in this game folder.");
                    return ExitCode.Done;
                }
                if (o.ModLanguage != null && !ModInstaller.IsLanguageCode(o.ModLanguage))
                {
                    say("Not a language code: " + o.ModLanguage + ". Nothing was changed.");
                    return ExitCode.Failed;
                }
                using (Stream package = o.Repair ? null : host.OpenPackage())
                {
                    if (o.Repair)
                    {
                        inst.SetUpLoader(say);
                    }
                    else if (package != null)
                    {
                        // As the window asks before it puts an older version over a newer one, quiet mode does not do it
                        // unasked: an old setup run by a script would otherwise take a newer mod back.
                        Version installed = inst.InstalledVersion, own = host.OwnVersion();
                        if (o.Force || !Versions.IsNewer(installed, own))
                        {
                            inst.Install(package, say);
                            inst.InstallUpdaterCopy(host.SetupPath);
                        }
                        else
                        {
                            string newer = "Chainsaw Warrior Access " + Versions.Show(installed) + " is installed, which is newer than this setup's " + Versions.Show(own) + ". ";
                            LoaderState loader = inst.CheckLoader();
                            if (loader != LoaderState.Gone && loader != LoaderState.BootMissing)
                            {
                                say(newer + "Nothing was changed; --force installs " + Versions.Show(own) + " anyway.");
                                return ExitCode.NewerInstalled;
                            }
                            // A Steam update took the loader away, and the game starts no mod at all: the newer mod stays as
                            // it is, and only its loader is put back.
                            say(newer + "It is kept, and only its loader is set up again.");
                            inst.SetUpLoader(say);
                        }
                    }
                    else if (Directory.Exists(inst.ModDir))
                    {
                        // A setup built without the package (a developer build): the mod's files are already in place, only
                        // the loader is needed.
                        inst.SetUpLoader(say);
                    }
                    else
                    {
                        say("Nothing to install: this setup has no built-in package, and the mod's files are not in the game folder.");
                        return ExitCode.NoPackage;
                    }
                }
                if (o.ModLanguage != null) inst.WriteLanguage(o.ModLanguage);
                if (o.StartGame) host.StartGame(true);
                say("Done.");
                return ExitCode.Done;
            }
            catch (UnauthorizedAccessException e)
            {
                say(e.Message + " Run the setup as administrator.");
                return ExitCode.AccessDenied;
            }
            catch (Exception e)
            {
                say(e.Message);
                SetupLog.Write(e.ToString());
                return ExitCode.Failed;
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            // Mono.Cecil is embedded: the game's CWAccess folder holds an older Cecil that the mod's Harmony needs.
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                if (!e.Name.StartsWith("Mono.Cecil,")) return null;
                using (Stream st = typeof(Program).Assembly.GetManifestResourceStream("Mono.Cecil.dll"))
                {
                    var bytes = new byte[st.Length];
                    st.Read(bytes, 0, bytes.Length);
                    return Assembly.Load(bytes);
                }
            };
            Options options = Options.Parse(args);
            if (options.Quiet) return QuietMode.Run(options, new QuietHost());
            try
            {
                string game = ModInstaller.ResolveGameFolder(options.GameDir, Application.ExecutablePath);
                SetupText.Init(game);
                if (options.ModLanguage != null) SetupText.Use(game, options.ModLanguage);
                // A translator finds in the log which lines of their file the window shows in English, and why.
                SetupLog.CheckLanguage(game, SetupText.Current);
            }
            catch (Exception e)
            {
                SetupLog.Write("The setup's language could not be read, English is used: " + e.Message);
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(options));
            return 0;
        }
    }
}
