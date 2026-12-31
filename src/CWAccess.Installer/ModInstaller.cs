using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace CWAccess.Installer
{
    /// <summary>Where the game stands with the mod's loader, the call the setup adds to the game.</summary>
    public enum LoaderState
    {
        /// <summary>The mod is not installed and the game does not call it.</summary>
        Off,

        /// <summary>The game calls the loader, and the loader is in place.</summary>
        Ready,

        /// <summary>
        /// The mod is installed, but the game no longer calls its loader: a Steam update or "Verify integrity of game
        /// files" put back the game's own Assembly-CSharp.dll.
        /// </summary>
        Gone,

        /// <summary>The game calls the loader, but CWAccess.Boot.dll is missing from the game's Managed folder.</summary>
        BootMissing,

        /// <summary>The game's Assembly-CSharp.dll could not be read.</summary>
        Unreadable,
    }

    /// <summary>
    /// Installs, updates and removes the mod in a Chainsaw Warrior folder.
    ///
    /// Unity 4 games cannot use the usual mod loaders, so installing adds one call at the start of the game's
    /// CUIManager.Initialise (in the player's own Assembly-CSharp.dll) to CWAccess.Boot, which loads the mod from the
    /// CWAccess folder. The untouched file is kept as Assembly-CSharp.dll.cwaccess-original and put back on uninstall.
    /// </summary>
    public sealed class ModInstaller
    {
        public const string GameExe = "CWSteamPC.exe";
        public const string DataDir = "CWSteamPC_Data";
        public const string ModFolder = "CWAccess";
        public const string BootDll = "CWAccess.Boot.dll";
        public const string BackupSuffix = ".cwaccess-original";
        public const string SetupName = "CWAccess-Setup.exe";
        public const int SteamAppId = 251710;

        /// <summary>Files of the player that an update must not replace.</summary>
        private static readonly HashSet<string> Keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CWAccess.ini", "strings.txt" };

        /// <summary>
        /// The folder in the mod's folder where its backupsaves command puts copies of the player's saves. They are the
        /// player's own, and may be the only copies: uninstalling never deletes them, also when the settings go.
        /// </summary>
        public const string SaveBackupFolder = "saves-backup";

        private static readonly Regex Placeholder = new Regex(@"\{\d+\}");

        public ModInstaller(string gameDir)
        {
            GameDir = gameDir;
        }

        public string GameDir { get; }

        public string ModDir => Path.Combine(GameDir, ModFolder);

        public string ManagedDir => Path.Combine(GameDir, DataDir, "Managed");

        public string AssemblyPath => Path.Combine(ManagedDir, "Assembly-CSharp.dll");

        public string BackupPath => AssemblyPath + BackupSuffix;

        public string UpdaterPath => Path.Combine(ModDir, SetupName);

        /// <summary>The program doing the install; tests set it to act as the setup running from the game folder.</summary>
        public string RunningProgram { get; set; } = Process.GetCurrentProcess().MainModule.FileName;

        /// <summary>True once the running setup was renamed out of the way (Windows keeps the old name for it).</summary>
        private bool runningMoved;

        public static bool IsGameFolder(string dir)
        {
            return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, GameExe)) && Directory.Exists(Path.Combine(dir, DataDir));
        }

        /// <summary>The version of the installed mod (CWAccess.dll), or null.</summary>
        public Version InstalledVersion
        {
            get
            {
                string dll = Path.Combine(ModDir, "CWAccess.dll");
                if (!File.Exists(dll)) return null;
                try
                {
                    return Versions.Normalize(new Version(FileVersionInfo.GetVersionInfo(dll).FileVersion));
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        /// <summary>
        /// True when the game calls the mod's loader. For showing: a game file that cannot be read counts as false, and
        /// the work that changes files checks again strictly and stops instead of guessing.
        /// </summary>
        public bool IsPatched
        {
            get
            {
                try
                {
                    return HookPresent();
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>True when the game's file holds the call to the loader; throws when the file cannot be read.</summary>
        private bool HookPresent()
        {
            return File.Exists(AssemblyPath) && Patcher.IsPatched(AssemblyPath, ManagedDir);
        }

        /// <summary>
        /// Whether the game starts the mod. A Steam update removes the loader's call without anything in the game
        /// noticing (that call is the only way the mod's code runs), so the setup looks. Never throws.
        /// </summary>
        public LoaderState CheckLoader()
        {
            bool hook;
            try
            {
                hook = HookPresent();
            }
            catch (Exception)
            {
                return LoaderState.Unreadable;
            }
            if (hook) return File.Exists(Path.Combine(ManagedDir, BootDll)) ? LoaderState.Ready : LoaderState.BootMissing;
            return InstalledVersion != null ? LoaderState.Gone : LoaderState.Off;
        }

        /// <summary>Something of the mod is in the game: its folder, its loader, the call to it or the kept original.</summary>
        public bool HasModFiles => Directory.Exists(ModDir) || File.Exists(Path.Combine(ManagedDir, BootDll)) || File.Exists(BackupPath) || IsPatched;

        public static bool GameRunning()
        {
            return Process.GetProcessesByName(Path.GetFileNameWithoutExtension(GameExe)).Length > 0;
        }

        /// <summary>
        /// Extracts a release package (a zip whose files are in a CWAccess folder) into the game, then sets up the
        /// loader. The player's settings are kept. Returns the number of files written.
        /// </summary>
        public int Install(Stream package, Action<string> report)
        {
            Directory.CreateDirectory(ModDir);
            string running = RunningProgram;
            string root = Path.GetFullPath(ModDir) + Path.DirectorySeparatorChar;
            var plan = new List<KeyValuePair<ZipArchiveEntry, string>>();
            using (var zip = new ZipArchive(package, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry e in zip.Entries)
                {
                    string name = e.FullName.Replace('\\', '/');
                    if (!name.StartsWith(ModFolder + "/", StringComparison.OrdinalIgnoreCase) || name.EndsWith("/")) continue;
                    string rel = name.Substring(ModFolder.Length + 1);
                    string dest = Path.GetFullPath(Path.Combine(ModDir, rel.Replace('/', Path.DirectorySeparatorChar)));
                    // Never write outside the mod folder.
                    if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                    if (Keep.Contains(Path.GetFileName(dest)) && File.Exists(dest)) continue;
                    plan.Add(new KeyValuePair<ZipArchiveEntry, string>(e, dest));
                }
                // The running setup is renamed out of the way below; any other file held open stops the update here.
                CheckNotInUse(plan.Select(p => p.Value).Where(d => !string.Equals(d, running, StringComparison.OrdinalIgnoreCase)));
                foreach (KeyValuePair<ZipArchiveEntry, string> p in plan)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(p.Value));
                    if (!runningMoved && string.Equals(p.Value, running, StringComparison.OrdinalIgnoreCase)) MoveAside(p.Value);
                    p.Key.ExtractToFile(p.Value, true);
                }
            }
            Tell(report, () => SetupText.F("ev_files", "Copied {0} files to {1}.", plan.Count, ModDir));
            SetUpLoader(report);
            return plan.Count;
        }

        /// <summary>
        /// Copies CWAccess.Boot into the game and adds its call to the game's code (once). Also what sets the mod up
        /// again after a Steam update: the game's new file becomes the kept original.
        /// </summary>
        public void SetUpLoader(Action<string> report)
        {
            // Everything is checked before anything is changed, so a set-up that cannot work leaves the game as it was.
            string boot = Path.Combine(ModDir, BootDll);
            if (!File.Exists(boot)) throw Missing(BootDll, ModDir);
            if (!File.Exists(AssemblyPath)) throw Missing(Path.GetFileName(AssemblyPath), ManagedDir);
            bool hooked = HookPresent();
            File.Copy(boot, Path.Combine(ManagedDir, BootDll), true);
            if (hooked)
            {
                Tell(report, () => SetupText.T("ev_already_patched", "The game was already set up for the mod."));
                return;
            }
            // The file on disk is the game's own: keep it (again, in case Steam updated the game).
            Patcher.Patch(AssemblyPath, ManagedDir, BackupPath);
            Tell(report, () => SetupText.T("ev_patched", "Added the mod's loader to the game. The original file is kept as Assembly-CSharp.dll.cwaccess-original."));
        }

        private static FileNotFoundException Missing(string file, string folder)
        {
            return new FileNotFoundException(SetupText.F("err_missing_file", "{0} is missing from {1}.", file, folder), Path.Combine(folder, file));
        }

        /// <summary>
        /// Stops before anything is changed when a file to be replaced is held open by another program: the update
        /// would otherwise stop halfway, leaving old and new files of the mod together.
        /// </summary>
        private void CheckNotInUse(IEnumerable<string> files)
        {
            foreach (string f in files)
            {
                if (InUse(f)) throw new IOException(SetupText.F("err_in_use", "{0} is in use by another program. Close Chainsaw Warrior and any program using that file, then try again.", Shown(f)));
            }
        }

        /// <summary>True when another program holds the file open, so it cannot be replaced now.</summary>
        private static bool InUse(string path)
        {
            for (int i = 0; File.Exists(path); i++)
            {
                try
                {
                    using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return false;
                }
                catch (IOException)
                {
                    // A virus scanner holds a new file for a moment; a program that runs holds it until it ends.
                    if (i == 3) return true;
                    Thread.Sleep(250);
                }
            }
            return false;
        }

        /// <summary>A file of the game folder as the player knows it (CWAccess\CWAccess.dll).</summary>
        private string Shown(string path)
        {
            string root = Path.GetFullPath(GameDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return path.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? path.Substring(root.Length) : path;
        }

        /// <summary>
        /// Reports a line of the work. Neither making the text nor showing it may stop the work halfway (a translation
        /// with a stray brace once stopped an install after the files and before the loader): SetupText.F shows the
        /// English line for a translation it cannot fill in, and anything else that goes wrong is only logged.
        /// </summary>
        private static void Tell(Action<string> report, Func<string> text)
        {
            if (report == null) return;
            string line;
            try
            {
                line = text();
            }
            catch (Exception e)
            {
                SetupLog.Write("A setup text could not be made: " + e.Message);
                return;
            }
            try
            {
                report(line);
            }
            catch (Exception e)
            {
                SetupLog.Write("Could not show \"" + line + "\": " + e.Message);
            }
        }

        /// <summary>Copies a setup program into the mod folder as the updater (the running one is renamed first).</summary>
        public string InstallUpdaterCopy(string setupExe)
        {
            Directory.CreateDirectory(ModDir);
            if (!string.Equals(Path.GetFullPath(setupExe), Path.GetFullPath(UpdaterPath), StringComparison.OrdinalIgnoreCase))
            {
                // Renamed once only: after that the file there is a copy that can be replaced.
                if (!runningMoved && File.Exists(UpdaterPath) && string.Equals(RunningProgram, UpdaterPath, StringComparison.OrdinalIgnoreCase)) MoveAside(UpdaterPath);
                File.Copy(setupExe, UpdaterPath, true);
            }
            return UpdaterPath;
        }

        /// <summary>A running program cannot be overwritten or deleted but can be renamed; the copy is removed next start.</summary>
        private void MoveAside(string path)
        {
            string old = path + ".old";
            try
            {
                if (File.Exists(old)) File.Delete(old);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // An earlier setup still runs from there: use another name.
                old = path + "." + DateTime.Now.Ticks + ".old";
            }
            File.Move(path, old);
            runningMoved = true;
        }

        /// <summary>Deletes the renamed copies of earlier setups next to the given program (those still running stay).</summary>
        public static void RemoveOldCopies(string program)
        {
            string dir = Path.GetDirectoryName(program);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            foreach (string f in Directory.GetFiles(dir, Path.GetFileName(program) + ".*old"))
            {
                if (!f.EndsWith(".old", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    File.Delete(f);
                }
                catch (Exception)
                {
                    // Still running; removed next time.
                }
            }
        }

        /// <summary>Writes the setup program at the top of a release zip to a temporary file; null when there is none.</summary>
        public static string ExtractSetup(string zipPath)
        {
            using (ZipArchive zip = ZipFile.OpenRead(zipPath))
            {
                ZipArchiveEntry e = zip.GetEntry(SetupName);
                if (e == null) return null;
                string temp = Path.Combine(Path.GetTempPath(), "CWAccess-Setup-" + Guid.NewGuid().ToString("N") + ".exe");
                e.ExtractToFile(temp);
                return temp;
            }
        }

        /// <summary>
        /// Puts the game's original file back and removes the mod (its settings too when keepSettings is false). Copies of
        /// the player's saves stay. A file that cannot be deleted (in use, or this very program) is left behind and named.
        /// </summary>
        public void Uninstall(bool keepSettings, Action<string> report)
        {
            // Strict: when the game's file cannot be read, nothing is removed (the kept original may be needed).
            if (HookPresent())
            {
                if (!File.Exists(BackupPath)) throw new FileNotFoundException(SetupText.T("err_no_backup", "The backup of Assembly-CSharp.dll is missing. Use Steam's Verify integrity of game files instead."));
                File.Copy(BackupPath, AssemblyPath, true);
                Tell(report, () => SetupText.T("ev_restored", "Restored the game's original Assembly-CSharp.dll."));
            }
            if (File.Exists(BackupPath)) File.Delete(BackupPath);
            string boot = Path.Combine(ManagedDir, BootDll);
            if (File.Exists(boot)) File.Delete(boot);
            var left = new List<string>();
            string saves = Path.Combine(ModDir, SaveBackupFolder);
            bool savesKept = false;
            if (Directory.Exists(ModDir))
            {
                string running = RunningProgram;
                foreach (string f in Directory.GetFiles(ModDir, "*", SearchOption.AllDirectories))
                {
                    if (keepSettings && Keep.Contains(Path.GetFileName(f))) continue;
                    if (f.StartsWith(saves + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    {
                        savesKept = true;
                        continue;
                    }
                    if (string.Equals(f, running, StringComparison.OrdinalIgnoreCase))
                    {
                        // This program: Windows deletes no running program.
                        left.Add(f);
                        continue;
                    }
                    try
                    {
                        File.Delete(f);
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    {
                        // In use (the speech helper of a running game) or read-only.
                        left.Add(f);
                    }
                }
                foreach (string d in Directory.GetDirectories(ModDir, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length).Concat(new[] { ModDir }))
                {
                    try
                    {
                        if (Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d);
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    {
                        // Open in Explorer, say: an empty folder stays.
                    }
                }
            }
            foreach (string f in left) Tell(report, () => SetupText.F("ev_left_behind", "{0} is in use and was left in place; delete it later.", Shown(f)));
            if (savesKept) Tell(report, () => SetupText.F("ev_saves_kept", "The copies of your saves were kept, in {0}.", Shown(saves)));
            Tell(report, () => SetupText.T("ev_uninstalled", "The mod was removed from the game."));
        }

        /// <summary>
        /// Writes "Language = code" into the mod's settings file (created when missing). A file the player made read-only, to
        /// keep the settings as they are, gets the language chosen for it here too and stays read-only: the mod is installed
        /// by then, and restarting as administrator would not help.
        /// </summary>
        public void WriteLanguage(string code)
        {
            Directory.CreateDirectory(ModDir);
            string ini = Path.Combine(ModDir, "CWAccess.ini");
            var lines = File.Exists(ini) ? File.ReadAllLines(ini, Encoding.UTF8).ToList() : new List<string>();
            int i = lines.FindIndex(l => Regex.IsMatch(l, @"^\s*Language\s*="));
            string line = "Language = " + code;
            if (i >= 0) lines[i] = line;
            else lines.Add(line);
            bool locked = File.Exists(ini) && (File.GetAttributes(ini) & FileAttributes.ReadOnly) != 0;
            if (locked) File.SetAttributes(ini, File.GetAttributes(ini) & ~FileAttributes.ReadOnly);
            File.WriteAllLines(ini, lines, new UTF8Encoding(false));
            if (locked) File.SetAttributes(ini, File.GetAttributes(ini) | FileAttributes.ReadOnly);
        }

        /// <summary>The mod's Language setting from CWAccess.ini, or null.</summary>
        public string ReadLanguage()
        {
            string ini = Path.Combine(ModDir, "CWAccess.ini");
            if (!File.Exists(ini)) return null;
            foreach (string l in File.ReadAllLines(ini, Encoding.UTF8))
            {
                Match m = Regex.Match(l, @"^\s*Language\s*=\s*(\S+)\s*$");
                if (m.Success) return m.Groups[1].Value;
            }
            return null;
        }

        /// <summary>Whether the installed mod can speak this language: English, or one with a file in CWAccess\Languages.</summary>
        public bool HasLanguage(string code)
        {
            return string.Equals(code, "en", StringComparison.OrdinalIgnoreCase) || (IsLanguageCode(code) && File.Exists(Path.Combine(ModDir, "Languages", code + ".txt")));
        }

        /// <summary>
        /// A language code as the mod's language files are named (th, pt-BR, auto): letters, digits, - and _. Anything
        /// else from the command line could write other settings into CWAccess.ini.
        /// </summary>
        public static bool IsLanguageCode(string code)
        {
            return code != null && Regex.IsMatch(code, @"^[A-Za-z0-9_-]{1,32}\z");
        }

        /// <summary>
        /// The lines of the [setup] section of a language file in the game folder that the setup cannot use, each with
        /// the reason, for the setup log: the window shows those lines in English, and a translator wants to know why.
        /// The English texts come from Languages\template.txt when it is there.
        /// </summary>
        public List<string> UnusableSetupTexts(string code)
        {
            var result = new List<string>();
            if (!IsLanguageCode(code)) return result;
            string dir = Path.Combine(ModDir, "Languages");
            string path = Path.Combine(dir, code + ".txt");
            if (!File.Exists(path)) return result;
            try
            {
                Dictionary<string, string> lines = SetupSection(path);
                string template = Path.Combine(dir, "template.txt");
                Dictionary<string, string> english = File.Exists(template) ? SetupSection(template) : new Dictionary<string, string>();
                foreach (KeyValuePair<string, string> kv in lines)
                {
                    if (kv.Value.Length == 0) continue;
                    english.TryGetValue(kv.Key, out string en);
                    if (en != null && !SamePlaceholders(en, kv.Value)) result.Add(kv.Key + ": its {0} {1} placeholders differ from English");
                    else if (Placeholder.IsMatch(en ?? kv.Value) && !FillsIn(kv.Value)) result.Add(kv.Key + ": a { or } that is not part of a placeholder");
                }
            }
            catch (Exception e)
            {
                result.Add(code + ".txt could not be checked: " + e.Message);
            }
            return result;
        }

        private static Dictionary<string, string> SetupSection(string path)
        {
            LanguageFile f = LanguageFile.Parse(File.ReadAllText(path, Encoding.UTF8));
            return f.Sections.TryGetValue("setup", out Dictionary<string, string> s) ? s : new Dictionary<string, string>();
        }

        private static bool SamePlaceholders(string english, string translated)
        {
            try
            {
                return LanguageFile.PlaceholdersMatch(english, translated);
            }
            catch (Exception)
            {
                // A placeholder number too big to read ({99999999999}).
                return false;
            }
        }

        private static bool FillsIn(string text)
        {
            try
            {
                string.Format(text, new object[32]);
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        // ------------------------------------------------------------------ finding the game

        /// <summary>
        /// The game folder to work on. A folder given on the command line is used only when it is a game folder: a typing
        /// mistake must never send the setup to another copy of the game (quiet mode patches without asking). Without one:
        /// this program's folder, the one above it, then Steam's libraries (find stands in for FindGame in tests).
        /// </summary>
        public static string ResolveGameFolder(string given, string setupPath, Func<IEnumerable<string>, string> find = null)
        {
            if (given != null)
            {
                try
                {
                    // "D:" means the drive: Windows would take it for the folder in use there, which could be another copy.
                    if (given.Length == 2 && given[1] == Path.VolumeSeparatorChar) given += Path.DirectorySeparatorChar;
                    string full = Path.GetFullPath(given);
                    // "D:\Games\CW\" is the same folder as "D:\Games\CW", and is shown and passed on that way.
                    string root = Path.GetPathRoot(full) ?? string.Empty;
                    if (full.Length > root.Length) full = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    return IsGameFolder(full) ? full : null;
                }
                catch (Exception e) when (e is ArgumentException || e is NotSupportedException || e is IOException || e is SecurityException)
                {
                    return null;
                }
            }
            string exeDir = Path.GetDirectoryName(setupPath);
            var near = new[] { exeDir, string.IsNullOrEmpty(exeDir) ? null : Path.GetDirectoryName(exeDir) };
            return find != null ? find(near) : FindGame(near);
        }

        public static string FindGame(IEnumerable<string> extra = null)
        {
            var candidates = new List<string>();
            if (extra != null) candidates.AddRange(extra);
            foreach (string lib in SteamLibraries()) candidates.Add(Path.Combine(lib, "steamapps", "common", "ChainsawWarrior"));
            foreach (string c in candidates)
            {
                if (IsGameFolder(c)) return Path.GetFullPath(c);
            }
            return null;
        }

        public static IEnumerable<string> SteamLibraries()
        {
            var roots = SteamRoots(RegistrySteamPaths(), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
            var result = new List<string>(roots);
            foreach (string root in roots)
            {
                try
                {
                    string vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
                    if (File.Exists(vdf)) result.AddRange(LibraryPaths(File.ReadAllText(vdf)));
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException || e is SecurityException)
                {
                    // A Steam folder that cannot be read: the others are still looked at.
                }
            }
            return result.Distinct(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// The folders Steam may be installed in: where Windows' registry says Steam is (Steam on another drive, such as
        /// D:\Steam), then the usual Program Files folders. Steam writes its path with "/" and in lower case
        /// ("d:/steam"); empty or unusable values are left out, and each folder comes once.
        /// </summary>
        public static List<string> SteamRoots(IEnumerable<string> registryPaths, string programFilesX86, string programFiles)
        {
            var result = new List<string>();
            var candidates = new List<string>();
            if (registryPaths != null) candidates.AddRange(registryPaths);
            if (!string.IsNullOrEmpty(programFilesX86)) candidates.Add(Path.Combine(programFilesX86, "Steam"));
            if (!string.IsNullOrEmpty(programFiles)) candidates.Add(Path.Combine(programFiles, "Steam"));
            foreach (string c in candidates)
            {
                if (string.IsNullOrWhiteSpace(c)) continue;
                string path = c.Trim().Trim('"').Replace('/', Path.DirectorySeparatorChar);
                if (path.Length > 3) path = path.TrimEnd(Path.DirectorySeparatorChar);
                if (path.Length == 0 || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0) continue;
                int same = result.FindIndex(r => string.Equals(r, path, StringComparison.OrdinalIgnoreCase));
                if (same < 0) result.Add(path);
                // The same folder again: shown as InstallPath or Windows writes it, not in Steam's lower case.
                else if (result[same] == result[same].ToLowerInvariant()) result[same] = path;
            }
            return result;
        }

        /// <summary>Steam's folder as the registry gives it: the user's SteamPath, then the machine's InstallPath (32 and 64-bit views).</summary>
        private static IEnumerable<string> RegistrySteamPaths()
        {
            var paths = new List<string>();
            AddRegistryValue(paths, Microsoft.Win32.Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath");
            AddRegistryValue(paths, Microsoft.Win32.Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
            AddRegistryValue(paths, Microsoft.Win32.Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath");
            return paths;
        }

        private static void AddRegistryValue(List<string> paths, Microsoft.Win32.RegistryKey hive, string key, string name)
        {
            try
            {
                using (Microsoft.Win32.RegistryKey k = hive.OpenSubKey(key))
                {
                    if (k?.GetValue(name) is string value && value.Length > 0) paths.Add(value);
                }
            }
            catch (Exception e) when (e is SecurityException || e is UnauthorizedAccessException || e is IOException)
            {
                // Not allowed to read it: the usual folders are still looked at.
            }
        }

        /// <summary>The "path" entries of Steam's libraryfolders.vdf.</summary>
        public static IEnumerable<string> LibraryPaths(string vdf)
        {
            foreach (Match m in Regex.Matches(vdf ?? string.Empty, "\"path\"\\s+\"([^\"]+)\""))
            {
                yield return m.Groups[1].Value.Replace("\\\\", "\\");
            }
        }

        // ------------------------------------------------------------------ starting the game

        [DllImport("user32.dll")]
        private static extern bool EnumChildWindows(IntPtr parent, EnumProc callback, IntPtr param);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int max);

        [DllImport("user32.dll")]
        private static extern IntPtr PostMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);

        private delegate bool EnumProc(IntPtr hwnd, IntPtr param);

        /// <summary>
        /// Starts the game through Steam. When pressPlay is set, waits up to a minute for Unity's "Chainsaw Warrior
        /// Configuration" window and presses its Play! button (that window shows its buttons to screen readers only
        /// as unnamed panes). Returns true when Play was pressed.
        /// </summary>
        public static bool StartGame(bool pressPlay)
        {
            Process.Start(new ProcessStartInfo("steam://rungameid/" + SteamAppId) { UseShellExecute = true });
            if (!pressPlay) return false;
            for (int i = 0; i < 120; i++)
            {
                Thread.Sleep(500);
                foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(GameExe)))
                {
                    p.Refresh();
                    if (p.MainWindowHandle == IntPtr.Zero || !p.MainWindowTitle.Contains("Configuration")) continue;
                    IntPtr play = IntPtr.Zero;
                    EnumChildWindows(p.MainWindowHandle, (h, l) =>
                    {
                        var sb = new StringBuilder(64);
                        GetWindowText(h, sb, 64);
                        if (sb.ToString().StartsWith("Play")) play = h;
                        return true;
                    }, IntPtr.Zero);
                    if (play != IntPtr.Zero)
                    {
                        PostMessage(play, 0x00F5, IntPtr.Zero, IntPtr.Zero); // BM_CLICK
                        return true;
                    }
                }
            }
            return false;
        }
    }

    /// <summary>Adds / finds the call to CWAccess.Boot in the game's Assembly-CSharp.dll.</summary>
    public static class Patcher
    {
        private static ReaderParameters Reader(string managed)
        {
            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(managed);
            return new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Immediate, InMemory = true };
        }

        /// <summary>CUIManager.Initialise, where the call goes; null in a game version without it.</summary>
        private static MethodDefinition FindHookTarget(ModuleDefinition module)
        {
            TypeDefinition ui = module.GetType("CUIManager");
            return ui?.Methods.FirstOrDefault(m => m.Name == "Initialise" && m.IsStatic && m.Parameters.Count == 1 && m.HasBody);
        }

        /// <summary>The loader's entry: exactly public static void Start(), which the game calls.</summary>
        private static MethodDefinition StartMethod(ModuleDefinition boot)
        {
            TypeDefinition loader = boot.GetType("CWAccess.Boot.Loader") ?? throw new InvalidOperationException("CWAccess.Boot.Loader not found in " + ModInstaller.BootDll + ".");
            return loader.Methods.FirstOrDefault(m => m.Name == "Start" && m.IsStatic && m.IsPublic && !m.HasParameters)
                   ?? throw new InvalidOperationException("CWAccess.Boot.Loader.Start() not found in " + ModInstaller.BootDll + ".");
        }

        /// <summary>
        /// True when the call is there. A game version without CUIManager.Initialise cannot hold it (the call is only ever
        /// added there): false. Throws when the file cannot be read.
        /// </summary>
        public static bool IsPatched(string assembly, string managed)
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(assembly, Reader(managed)))
            {
                MethodDefinition m = FindHookTarget(module);
                return m != null && m.Body.Instructions.Take(3).Any(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference r && r.DeclaringType.FullName == "CWAccess.Boot.Loader");
            }
        }

        public static void Patch(string assembly, string managed)
        {
            Patch(assembly, managed, null);
        }

        /// <summary>
        /// Adds the call. The patched file is made first; only then is the file on disk copied to backup (when given)
        /// and replaced, so a game version the setup does not know is left as it was, with no backup made of it.
        /// </summary>
        public static void Patch(string assembly, string managed, string backup)
        {
            string temp = assembly + ".cwaccess-new";
            try
            {
                using (ModuleDefinition module = ModuleDefinition.ReadModule(assembly, Reader(managed)))
                using (ModuleDefinition boot = ModuleDefinition.ReadModule(Path.Combine(managed, ModInstaller.BootDll), Reader(managed)))
                {
                    MethodDefinition hook = FindHookTarget(module) ?? throw new InvalidOperationException("CUIManager.Initialise not found: unknown game version.");
                    MethodReference call = module.ImportReference(StartMethod(boot));
                    ILProcessor il = hook.Body.GetILProcessor();
                    il.InsertBefore(hook.Body.Instructions[0], il.Create(OpCodes.Call, call));
                    module.Write(temp);
                }
                if (backup != null)
                {
                    // A copy keeps the file's attributes: the backup of a read-only original would stop the next patch
                    // (after the original was made writable) and the uninstall.
                    Writable(backup);
                    File.Copy(assembly, backup, true);
                    Writable(backup);
                }
                File.Copy(temp, assembly, true);
            }
            finally
            {
                try
                {
                    if (File.Exists(temp)) File.Delete(temp);
                }
                catch (Exception)
                {
                    // Overwritten by the next patch.
                }
            }
        }

        private static void Writable(string path)
        {
            if (File.Exists(path)) File.SetAttributes(path, File.GetAttributes(path) & ~FileAttributes.ReadOnly);
        }
    }
}
