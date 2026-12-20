using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using CWAccess.Game;
using CWAccess.Nav;
using CWAccess.Speech;
using UnityEngine;

namespace CWAccess
{
    /// <summary>One line of the command file, taken apart and checked by DebugCommands.Parse.</summary>
    internal sealed class DebugCommand
    {
        public DebugCommand(string name, string text, string[] args)
        {
            Name = name;
            Text = text;
            Args = args;
        }

        /// <summary>The command in lower case: "key", "stat"...</summary>
        public readonly string Name;

        /// <summary>Everything after the command, trimmed: the text to say, a card id, an equipment or object name.</summary>
        public readonly string Text;

        /// <summary>The words after the command.</summary>
        public readonly string[] Args;

        /// <summary>
        /// The argument as the command uses it. key: the KeyCode; stat: the new value, of the field's type; skill: an
        /// ESkillType; gamestate: an EGameState; endscreen: an EEndGameType; perf: the seconds (a float); speech: "host"
        /// or "auto"; shot, achievementsay, achievementprogress, clearachievement, setstat: the name or id; sandbox: true for on,
        /// false for off, null to say which; bestscore: the key in meta.dat (EasyScore...). The default when none was given.
        /// </summary>
        public object Value;

        /// <summary>bestscore, setstat: the number.</summary>
        public int Number;

        /// <summary>stat: the player's field (PlayerStats).</summary>
        public FieldInfo Field;

        /// <summary>achievementprogress: the progress to report, of 100 (1 when none was given).</summary>
        public int Progress = 1;

        /// <summary>key: Shift held with the key.</summary>
        public bool Shift;

        /// <summary>key: Control held with the key.</summary>
        public bool Ctrl;
    }

    /// <summary>
    /// Developer testing only (setting CommandFile, off by default): reads commands from CWAccess\commands.txt, one per
    /// line, so the mod can be driven, and rare game situations set up, without the game window having focus. Usage
    /// lists the commands (the README says what each does; "help" writes them to the log). Each line is first checked by
    /// Parse, which needs no game, then run; a line that cannot be run is logged as a warning that says why.
    /// </summary>
    internal static class DebugCommands
    {
        /// <summary>Every command with what it takes; the first word is the command.</summary>
        internal static readonly string[] Usage =
        {
            "key KeyName [shift] [ctrl]",
            "say text",
            "state",
            "dump",
            "dumpgo ObjectName",
            "dumptexts",
            "dumplabels",
            "dumpcards",
            "gametemplate",
            "card CardId",
            "give EquipmentName",
            "stat FieldName value",
            "skill ST_Name",
            "gamestate GS_Name",
            "screen ScreenName",
            "endscreen [EndType]",
            "speech [host|auto]",
            "shot [name]",
            "perf [seconds]",
            "achievements",
            "achievementsay [AchievementId]",
            "achievementprogress [AchievementId] [1-99]",
            "steamachievements",
            "clearachievement AchievementId",
            "stats",
            "setstat StatName value",
            "keybindings",
            "sandbox [on|off]",
            "backupsaves",
            "deletesave 1-3",
            "restoresaves",
            "bestscore easy|medium|hard score",
            "help",
        };

        private static float nextPoll;
        private static string path;
        private static int failedReads;

        public static void Tick()
        {
            if (!Settings.CommandFile.Value) return;
            if (Clock.Now < nextPoll) return;
            nextPoll = Clock.Now + 0.2f;
            if (path == null)
            {
                if (Entry.ModDir == null) return;
                path = Path.Combine(Entry.ModDir, "commands.txt");
            }
            string taken = path + ".reading";
            if (!File.Exists(path) && !File.Exists(taken)) return;
            string[] lines;
            try
            {
                // Moved away before it is read: lines a script adds meanwhile go into a new commands.txt, read at the
                // next poll, instead of being deleted unread with this one. A file left by a failed read comes first.
                if (!File.Exists(taken)) File.Move(path, taken);
                lines = File.ReadAllLines(taken);
                // A read-only file could not be deleted, and would then be read again at every poll.
                File.SetAttributes(taken, FileAttributes.Normal);
                File.Delete(taken);
                failedReads = 0;
            }
            catch (Exception e)
            {
                // Usually still being written: next time. Said once when it lasts (2 seconds), so a file that stays
                // stuck, and holds up the commands after it, shows in the log.
                if (++failedReads == 10) Log.Warn("Cannot read the command file " + taken + " or " + path + ": " + e.Message);
                return;
            }
            foreach (string raw in lines) Execute(raw);
        }

        /// <summary>Tests: nothing read yet, the command file not looked for yet.</summary>
        internal static void ResetForTests()
        {
            nextPoll = 0f;
            path = null;
            failedReads = 0;
        }

        /// <summary>Checks and runs one line; a line that cannot be run is logged as a warning, a command that fails as an error.</summary>
        internal static void Execute(string raw)
        {
            string line = (raw ?? string.Empty).Trim();
            if (line.Length == 0) return;
            bool logged = false;
            try
            {
                DebugCommand c = Parse(line, out string error);
                // The scripts that drive the game read the line after "[cmd] state" as the state. It is worked out before
                // either line is written, so a warning that comes up meanwhile (a field not found) cannot get between them.
                string state = c != null && c.Name == "state" ? StateLine() : null;
                Log.Info("[cmd] " + line);
                logged = true;
                if (c == null) Log.Warn(error);
                else if (state != null) Log.Info(state);
                else Run(c);
            }
            catch (Exception e)
            {
                if (!logged) Log.Info("[cmd] " + line);
                Log.Error("Command failed: " + e);
            }
        }

        /// <summary>
        /// Takes a line apart and checks its arguments, without the game: null, and the reason in error, for a line that
        /// is not a command or whose arguments are wrong. Commands are found in any case; so are key, state and enum names.
        /// </summary>
        internal static DebugCommand Parse(string line, out string error)
        {
            string trimmed = (line ?? string.Empty).Trim();
            string[] words = trimmed.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                error = "No command";
                return null;
            }
            var args = new string[words.Length - 1];
            Array.Copy(words, 1, args, 0, args.Length);
            var c = new DebugCommand(words[0].ToLowerInvariant(), trimmed.Substring(words[0].Length).Trim(), args);
            error = Check(c);
            return error == null ? c : null;
        }

        /// <summary>Null when the command's arguments are right (and its Value set), else what is wrong.</summary>
        private static string Check(DebugCommand c)
        {
            string[] a = c.Args;
            switch (c.Name)
            {
                case "state":
                case "dump":
                case "dumptexts":
                case "dumplabels":
                case "dumpcards":
                case "gametemplate":
                case "achievements":
                case "steamachievements":
                case "keybindings":
                case "stats":
                case "backupsaves":
                case "restoresaves":
                case "help":
                    return a.Length == 0 ? null : c.Name + ": takes nothing after it (" + c.Text + ")";
                case "sandbox":
                    if (a.Length > 1 || (a.Length == 1 && !Is(a[0], "on") && !Is(a[0], "off"))) return Needs(c);
                    c.Value = a.Length == 0 ? null : (object)Is(a[0], "on");
                    return null;
                case "clearachievement":
                    if (a.Length != 1) return Needs(c);
                    c.Value = a[0];
                    return null;
                case "bestscore":
                    return CheckBestScore(c);
                case "setstat":
                    int value;
                    if (a.Length != 2 || !int.TryParse(a[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out value) || value < 0) return Needs(c);
                    c.Value = a[0];
                    c.Number = value;
                    return null;
                case "deletesave":
                    int slot;
                    if (a.Length != 1 || !int.TryParse(a[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out slot) || slot < 1 || slot > 3) return Needs(c);
                    c.Value = slot;
                    return null;
                case "say":
                case "dumpgo":
                case "card":
                case "give":
                case "screen":
                    return c.Text.Length > 0 ? null : Needs(c);
                case "key":
                    return CheckKey(c);
                case "stat":
                    return CheckStat(c);
                case "skill":
                    return a.Length == 1 ? EnumValue(c, a[0], typeof(ESkillType), "skill") : Needs(c);
                case "gamestate":
                    return a.Length == 1 ? EnumValue(c, a[0], typeof(EGameState), "game state") : Needs(c);
                case "endscreen":
                    if (a.Length == 0)
                    {
                        c.Value = EEndGameType.lose_time;
                        return null;
                    }
                    return a.Length == 1 ? EnumValue(c, a[0], typeof(EEndGameType), "end") : Needs(c);
                case "speech":
                    if (a.Length > 1 || (a.Length == 1 && !Is(a[0], "host") && !Is(a[0], "auto"))) return Needs(c);
                    c.Value = a.Length == 1 && Is(a[0], "host") ? "host" : "auto";
                    return null;
                case "shot":
                    c.Value = c.Text.Length > 0 ? c.Text : "shot";
                    return null;
                case "achievementsay":
                    if (a.Length > 1) return Needs(c);
                    c.Value = a.Length == 1 ? a[0] : "ACHIEVEMENT_WIN_HARD";
                    return null;
                case "achievementprogress":
                    if (a.Length > 2) return Needs(c);
                    c.Value = a.Length >= 1 ? a[0] : "ACHIEVEMENT_KILLS_TOTAL";
                    if (a.Length == 2)
                    {
                        // The mod says each progress once (the same number again is silent): a new number is heard.
                        int n;
                        if (!int.TryParse(a[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < 1 || n > 99) return Needs(c);
                        c.Progress = n;
                    }
                    return null;
                case "perf":
                    return CheckPerf(c);
                default:
                    return "Unknown command: " + c.Name + " (\"help\" lists the commands)";
            }
        }

        private static string CheckBestScore(DebugCommand c)
        {
            string[] a = c.Args;
            int score;
            string key = a.Length == 2 ? BestScoreKey(a[0]) : null;
            if (key == null || !int.TryParse(a[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out score) || score < 0) return Needs(c);
            c.Value = key;
            c.Number = score;
            return null;
        }

        /// <summary>
        /// The key in meta.dat of a difficulty's best score (CGameManager.SaveMetaData), by the name the Achievements
        /// screen gives it (Easy, Medium, Hard), in any case; null for any other word.
        /// </summary>
        internal static string BestScoreKey(string difficulty)
        {
            if (Is(difficulty, "easy")) return "EasyScore";
            if (Is(difficulty, "medium")) return "MedScore";
            if (Is(difficulty, "hard")) return "HardScore";
            return null;
        }

        private static string CheckKey(DebugCommand c)
        {
            string[] a = c.Args;
            if (a.Length == 0) return Needs(c);
            if (!TryEnum(typeof(KeyCode), a[0], out object key)) return "key: no key " + a[0] + " (Unity's KeyCode names: DownArrow, Return, F1, Alpha1, A...)";
            c.Value = key;
            for (int i = 1; i < a.Length; i++)
            {
                if (Is(a[i], "shift")) c.Shift = true;
                else if (Is(a[i], "ctrl")) c.Ctrl = true;
                else return "key: " + a[i] + " is neither shift nor ctrl";
            }
            return null;
        }

        private static string CheckStat(DebugCommand c)
        {
            string[] a = c.Args;
            if (a.Length != 2) return Needs(c);
            const BindingFlags Fields = BindingFlags.Public | BindingFlags.Instance;
            FieldInfo f = typeof(PlayerStats).GetField(a[0], Fields);
            try
            {
                if (f == null) f = typeof(PlayerStats).GetField(a[0], Fields | BindingFlags.IgnoreCase);
            }
            catch (AmbiguousMatchException)
            {
                return "stat: more than one field is called " + a[0] + " in another case; write it exactly";
            }
            if (f == null) return "stat: the player has no field " + a[0] + " (mnWounds, mnEndurance, mnPoison, mnRadiation, mnHtH, mnMarksman, mnReflex, mnCurrentTime...)";
            Type t = f.FieldType;
            c.Field = f;
            if (t.IsEnum) return EnumValue(c, a[1], t, f.Name);
            if (!typeof(IConvertible).IsAssignableFrom(t)) return "stat: " + f.Name + " is a " + t.Name + ", which cannot be set from text";
            try
            {
                c.Value = Convert.ChangeType(a[1], t, CultureInfo.InvariantCulture);
                return null;
            }
            catch (Exception e)
            {
                if (e is FormatException || e is OverflowException || e is InvalidCastException) return "stat: " + a[1] + " is not a value for " + f.Name + " (" + t.Name + ")";
                throw;
            }
        }

        private static string CheckPerf(DebugCommand c)
        {
            string[] a = c.Args;
            if (a.Length == 0)
            {
                c.Value = 10f;
                return null;
            }
            float seconds;
            try
            {
                seconds = a.Length == 1 ? float.Parse(a[0], NumberStyles.Float, CultureInfo.InvariantCulture) : float.NaN;
            }
            catch (Exception e)
            {
                if (!(e is FormatException || e is OverflowException)) throw;
                seconds = float.NaN;
            }
            // Not "seconds <= 0": that lets NaN through.
            if (!(seconds > 0f) || float.IsInfinity(seconds)) return "perf: " + c.Text + " is not a number of seconds above 0";
            c.Value = seconds;
            return null;
        }

        /// <summary>Sets c.Value to the value of the enum named word (any case; names only, not numbers).</summary>
        private static string EnumValue(DebugCommand c, string word, Type type, string what)
        {
            if (TryEnum(type, word, out object value))
            {
                c.Value = value;
                return null;
            }
            return c.Name + ": no " + what + " " + word + " (" + string.Join(", ", System.Enum.GetNames(type)) + ")";
        }

        private static bool TryEnum(Type type, string word, out object value)
        {
            foreach (string n in System.Enum.GetNames(type))
            {
                if (!Is(n, word)) continue;
                value = System.Enum.Parse(type, n);
                return true;
            }
            value = null;
            return false;
        }

        private static bool Is(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private static string Needs(DebugCommand c)
        {
            foreach (string u in Usage)
            {
                if (u == c.Name || u.StartsWith(c.Name + " ")) return c.Name + ": use " + u;
            }
            return c.Name + ": wrong arguments";
        }

        /// <summary>Runs a checked command. What it needs of the game (a game in progress, a screen) is checked here.</summary>
        internal static void Run(DebugCommand c)
        {
            switch (c.Name)
            {
                case "key":
                    AccessController.InjectKey((KeyCode)c.Value, c.Shift, c.Ctrl);
                    break;
                case "say":
                    Speaker.Say(c.Text);
                    break;
                case "state":
                    Log.Info(StateLine());
                    break;
                case "help":
                    foreach (string u in Usage) Log.Info("command: " + u);
                    break;
                case "dump":
                    Diagnostics.DumpScreen();
                    break;
                case "dumpgo":
                    Diagnostics.DumpObject(c.Text);
                    break;
                case "dumptexts":
                    DumpTexts();
                    break;
                case "dumplabels":
                    DumpLabels();
                    break;
                case "dumpcards":
                    DumpCards();
                    break;
                case "gametemplate":
                    WriteGameTemplate();
                    break;
                case "card":
                    ForceCard(c.Text);
                    break;
                case "give":
                    Give(c.Text);
                    break;
                case "stat":
                    SetStat(c.Field, c.Value);
                    break;
                case "skill":
                    if (InGame(c)) SetSkill((ESkillType)c.Value);
                    break;
                case "gamestate":
                    // Testing rare branches (lucky shot after a tied round ...): sets the game's state directly.
                    if (InGame(c)) SetGameState((EGameState)c.Value);
                    break;
                case "screen":
                    ShowScreen(c.Text);
                    break;
                case "endscreen":
                    ShowEndScreen((EEndGameType)c.Value);
                    break;
                case "speech":
                    Speaker.Force((string)c.Value);
                    break;
                case "shot":
                    Screenshot((string)c.Value);
                    break;
                case "perf":
                    Perf.Start(Clock.Now, (float)c.Value);
                    break;
                case "achievements":
                    ListAchievements();
                    break;
                case "achievementsay":
                    // What the mod says when this achievement is unlocked (speaks only; Steam is not touched).
                    Speaker.Say(Patches.Achievements.Unlocked((string)c.Value));
                    break;
                case "achievementprogress":
                    ShowAchievementProgress((string)c.Value, c.Progress);
                    break;
                case "steamachievements":
                    ListSteamAchievements();
                    break;
                case "clearachievement":
                    ClearAchievement((string)c.Value);
                    break;
                case "stats":
                    ListStats();
                    break;
                case "setstat":
                    SetStat((string)c.Value, c.Number);
                    break;
                case "keybindings":
                    ListKeyBindings();
                    break;
                case "sandbox":
                    Sandbox((bool?)c.Value);
                    break;
                case "backupsaves":
                    BackupSaves();
                    break;
                case "deletesave":
                    DeleteSave((int)c.Value);
                    break;
                case "restoresaves":
                    RestoreSaves();
                    break;
                case "bestscore":
                    SetBestScore((string)c.Value, c.Number);
                    break;
            }
        }

        /// <summary>
        /// Turns the sandbox on or off, or (null) only says which. It is turned on only when SandboxPatch is on every
        /// method through which the game writes to Steam; otherwise the log says which are missing.
        /// </summary>
        internal static void Sandbox(bool? on)
        {
            if (on == true && !Patches.TestSandbox.On)
            {
                List<string> uncovered;
                try
                {
                    uncovered = Patches.SandboxPatch.Uncovered();
                }
                catch (Exception e)
                {
                    Log.Warn("sandbox: not turned on; the patches could not be checked: " + e.Message);
                    return;
                }
                if (uncovered.Count > 0)
                {
                    Log.Warn("sandbox: not turned on; the game could still write to Steam through " + string.Join(", ", uncovered.ToArray()));
                    return;
                }
                Patches.TestSandbox.Kept = 0;
                Patches.TestSandbox.On = true;
            }
            else if (on == false)
            {
                Patches.TestSandbox.On = false;
            }
            Log.Info(Patches.TestSandbox.On
                ? "sandbox: on; the game's achievements, statistics, leaderboard scores and saves are kept from Steam (kept so far: " + Patches.TestSandbox.Kept + ")"
                : "sandbox: off; the game writes to Steam as usual (kept while it was on: " + Patches.TestSandbox.Kept + ")");
        }

        /// <summary>
        /// The statistics the game writes to Steam: the kills of each kind of enemy and the damage taken (CGame), each
        /// ending and the endings seen (CGameManager.ExitGame), and any other the achievements count.
        /// </summary>
        internal static List<string> StatNames(IEnumerable<Achievement> achievements)
        {
            var names = new List<string>
            {
                "stat_kills_zombie", "stat_kills_agent", "stat_kills_rat", "stat_kills_mutant", "stat_kills_meatmachine",
                "stat_kills_slime", "stat_kills_darkness", "stat_kills_trap", "stat_kills_total",
                "stat_damage_wound", "stat_damage_rads", "stat_damage_venom",
            };
            foreach (string ending in Enum.GetNames(typeof(EEndGameType))) names.Add("stat_ending_" + ending);
            names.Add("stat_endings_seen");
            if (achievements == null) return names;
            foreach (Achievement a in achievements)
            {
                if (a == null || a.Requirements == null) continue;
                foreach (Requirement r in a.Requirements)
                {
                    if (r != null && r.IsStat && !string.IsNullOrEmpty(r.Tag) && !names.Contains(r.Tag)) names.Add(r.Tag);
                }
            }
            return names;
        }

        /// <summary>The game's id of an achievement written in any case, or null when the game has no such achievement.</summary>
        internal static string AchievementId(IEnumerable<Achievement> achievements, string id)
        {
            if (achievements == null || string.IsNullOrEmpty(id)) return null;
            foreach (Achievement a in achievements)
            {
                if (a != null && Is(a.ID, id)) return a.ID;
            }
            return null;
        }

        /// <summary>"Screen Game context board game state GS_PreAction actions AT_TurnCard": the scripts read this line.</summary>
        internal static string StateLine()
        {
            return "Screen " + G.CurrentScreenName + " context " + (Navigator.Context != null ? Navigator.Context.Id : "none")
                   + (G.InGame ? " game state " + G.Game.meGameState + " actions " + string.Join(",", Array.ConvertAll(G.Actions, a => a.ToString())) : string.Empty);
        }

        private static bool InGame(DebugCommand c)
        {
            if (G.InGame) return true;
            Log.Warn(c.Name + ": no game in progress");
            return false;
        }

        private static void SetStat(FieldInfo f, object value)
        {
            if (!G.InGame)
            {
                Log.Warn("stat: no game in progress");
                return;
            }
            f.SetValue(G.Game.mpPlayer, value);
            Log.Info("Set " + f.Name + " = " + value);
        }

        private static void ShowScreen(string name)
        {
            var screens = R.GetStatic<Dictionary<string, GameObject>>(typeof(CUIManager), "mGameScreens");
            if (screens != null && screens.ContainsKey(name))
            {
                SetActiveScreen(name);
                return;
            }
            // Any case only when no name matches exactly.
            if (screens != null)
            {
                foreach (string known in screens.Keys)
                {
                    if (!Is(known, name)) continue;
                    SetActiveScreen(known);
                    return;
                }
            }
            var names = screens != null ? new List<string>(screens.Keys) : new List<string>();
            names.Sort(StringComparer.Ordinal);
            Log.Warn("screen: no screen " + name + " in this scene (" + string.Join(", ", names.ToArray()) + ")");
        }

        // The methods below call into Unity or Steam, which exist only in the game: each is a method of its own that is
        // never copied into its caller, so the rest of this class runs in the tests.

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SetActiveScreen(string name)
        {
            CUIManager.SetActiveScreen(name, 0.1f, 0.1f, false, true);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SetSkill(ESkillType skill)
        {
            G.Game.Skill = skill;
            Log.Info("Skill " + skill);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SetGameState(EGameState state)
        {
            G.Game.GameState = state;
            Log.Info("Game state " + state);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ShowEndScreen(EEndGameType type)
        {
            GameObject end = CUIManager.GetScreen("EndGame");
            CEndScreen screen = end != null ? end.GetComponent<CEndScreen>() : null;
            if (screen == null)
            {
                Log.Warn("endscreen: the game-over screen is not in this scene");
                return;
            }
            // No scores or Steam stats are written: only the screen is shown.
            screen.SetCompetitionState(false);
            screen.SetEndText(type, 1234);
            CUIManager.SetActiveScreen("EndGame", 0.1f, 0.1f, false, true);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Screenshot(string name)
        {
            string file = Path.Combine(Entry.ModDir, name + ".png");
            // "shot comic/s1_001" saves into a folder of its own.
            string dir = Path.GetDirectoryName(file);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            Application.CaptureScreenshot(file);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void WriteGameTemplate()
        {
            Log.Info("Wrote " + GameText.WriteTemplate(Entry.ModDir));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void DumpTexts()
        {
            var table = GameText.Table;
            var sb = new StringBuilder();
            if (table != null) foreach (var kv in table) sb.Append(kv.Key).Append(" = ").Append(kv.Value.Replace("\r", "").Replace("\n", "\\n")).Append('\n');
            File.WriteAllText(Path.Combine(Entry.ModDir, "game-texts.txt"), sb.ToString(), new UTF8Encoding(false));
            Log.Info("Wrote " + (table != null ? table.Count : 0) + " game texts");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void DumpLabels()
        {
            // Every label text loaded in this scene (active or not) that is not in the game's text table.
            var known = new HashSet<string>();
            if (GameText.Table != null) foreach (string v in GameText.Table.Values) known.Add(TextUtil.CleanRaw(v));
            var found = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(typeof(UILabel)))
            {
                var l = o as UILabel;
                if (l == null) continue;
                string t = TextUtil.CleanRaw(l.text);
                if (t.Length == 0 || known.Contains(t)) continue;
                found[t] = l.name;
            }
            var sb = new StringBuilder();
            foreach (var kv in found) sb.Append(kv.Key).Append("\t").Append(kv.Value).Append('\n');
            File.WriteAllText(Path.Combine(Entry.ModDir, "labels-" + Application.loadedLevelName + ".txt"), sb.ToString(), new UTF8Encoding(false));
            Log.Info("Wrote " + found.Count + " labels of scene " + Application.loadedLevelName);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ListAchievements()
        {
            // Read only: the game's achievements and whether Steam has them unlocked.
            foreach (Achievement a in CStatsManager.Achievements)
            {
                bool had = AurochDigital.StatsAndAchievements.instance != null && AurochDigital.StatsAndAchievements.instance.DidGetAchievement(a.ID);
                Log.Info("achievement " + a.ID + " = " + G.Text(a.Name) + (had ? " (unlocked)" : string.Empty) + ": " + Patches.Achievements.Unlocked(a.ID));
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ListKeyBindings()
        {
            // Read only: the game's own key bindings on buttons (they would act on keys besides the mod).
            foreach (UIButtonKeyBinding b in Resources.FindObjectsOfTypeAll(typeof(UIButtonKeyBinding)))
            {
                Log.Info("keybinding " + b.gameObject.name + " = " + b.keyCode + (b.enabled ? string.Empty : " (off)") + " in " + (b.transform.root != null ? b.transform.root.name : "?"));
            }
            foreach (UIButtonKeys k in Resources.FindObjectsOfTypeAll(typeof(UIButtonKeys)))
            {
                Log.Info("buttonkeys " + k.gameObject.name + " in " + (k.transform.root != null ? k.transform.root.name : "?"));
            }
            Log.Info("keybindings: done");
        }

        /// <summary>The game's save files in Steam Cloud (CSaveManager through CSavesSteam): the three slots and the meta file.</summary>
        private static readonly string[] SaveFiles = { "meta.dat", "save1.dat", "save2.dat", "save3.dat" };

        /// <summary>Where backupsaves puts each backup, in a folder of its own named by the time (yyyyMMdd-HHmmss).</summary>
        private static string SaveBackupRoot => Path.Combine(Entry.ModDir, SaveBackupFolder);

        /// <summary>The setup knows this folder by the same name (ModInstaller.SaveBackupFolder) and never deletes it.</summary>
        internal const string SaveBackupFolder = "saves-backup";

        /// <summary>The newest backup's folder, or null when there is none.</summary>
        internal static string NewestSaveBackup(string root)
        {
            if (!Directory.Exists(root)) return null;
            string newest = null;
            foreach (string dir in Directory.GetDirectories(root))
            {
                string name = Path.GetFileName(dir);
                if (IsBackupName(name) && (newest == null || string.CompareOrdinal(name, Path.GetFileName(newest)) > 0)) newest = dir;
            }
            return newest;
        }

        private static bool IsBackupName(string name)
        {
            if (name.Length != 15 || name[8] != '-') return false;
            for (int i = 0; i < name.Length; i++) if (i != 8 && (name[i] < '0' || name[i] > '9')) return false;
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void BackupSaves()
        {
            // Read only in Steam Cloud: copies the save files, byte for byte, so that restoresaves can put them back after
            // a test has saved over a slot or deleted one. A file missing from Steam Cloud is missing from the backup, and
            // complete.txt, written last, names it. Each backup goes into a new folder, so a backup made after a slot was
            // deleted never replaces an older one.
            if (!SteamManager.Initialized)
            {
                Log.Warn("backupsaves: Steam is not running");
                return;
            }
            string dir = Path.Combine(SaveBackupRoot, DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            if (Directory.Exists(dir))
            {
                Log.Warn("backupsaves: " + dir + " exists already; wait a second and try again");
                return;
            }
            // Every file is read before anything is written: a save that cannot be read would otherwise be missing from
            // the backup, and restoresaves would delete it from Steam Cloud as one that was not there.
            var read = new List<KeyValuePair<string, byte[]>>();
            var absent = new List<string>();
            foreach (string name in SaveFiles)
            {
                int size = Steamworks.SteamRemoteStorage.FileExists(name) ? Steamworks.SteamRemoteStorage.GetFileSize(name) : 0;
                if (size <= 0)
                {
                    absent.Add(name);
                    continue;
                }
                var data = new byte[size];
                int got = Steamworks.SteamRemoteStorage.FileRead(name, data, size);
                if (got != size)
                {
                    Log.Warn("backupsaves: could not read " + name + " (" + got + " of " + size + " bytes); no backup was made, try again");
                    return;
                }
                read.Add(new KeyValuePair<string, byte[]>(name, data));
            }
            Directory.CreateDirectory(dir);
            foreach (KeyValuePair<string, byte[]> f in read)
            {
                File.WriteAllBytes(Path.Combine(dir, f.Key), f.Value);
                Log.Info("backupsaves: " + f.Key + ", " + f.Value.Length + " bytes");
            }
            foreach (string name in absent) Log.Info("backupsaves: " + name + " is not in Steam Cloud");
            WriteBackupComplete(dir, absent);
            Log.Info("backupsaves: done, in " + dir);
        }

        /// <summary>
        /// The file that marks a backup as whole, written after its save files: one line for each save file that was
        /// not in Steam Cloud. Only those are deleted by restoresaves.
        /// </summary>
        internal const string BackupCompleteFile = "complete.txt";

        internal static void WriteBackupComplete(string dir, IEnumerable<string> absent)
        {
            var sb = new StringBuilder();
            foreach (string name in absent) sb.Append(name).Append('\n');
            File.WriteAllText(Path.Combine(dir, BackupCompleteFile), sb.ToString(), new UTF8Encoding(false));
        }

        /// <summary>
        /// Whether restoresaves may delete this save file from Steam Cloud: only when the backup is whole and the file
        /// was not in Steam Cloud when it was made. A backup without complete.txt (one made before 0.3.9, or one that
        /// stopped halfway) deletes nothing.
        /// </summary>
        internal static bool BackupSaysAbsent(string dir, string name)
        {
            string complete = Path.Combine(dir, BackupCompleteFile);
            if (!File.Exists(complete)) return false;
            foreach (string line in File.ReadAllLines(complete))
            {
                if (string.Equals(line.Trim(), name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void DeleteSave(int slot)
        {
            // The game's own deletion (nothing in the game calls it): Steam Cloud forgets the slot, and "Continue" no
            // longer points at it.
            if (!SteamManager.Initialized)
            {
                Log.Warn("deletesave: Steam is not running");
                return;
            }
            bool had = CSaveManager.SaveExists(slot);
            // On purpose, so also with the sandbox on.
            using (Patches.TestSandbox.Allow()) CSaveManager.DeleteSlot(slot);
            Log.Info("deletesave: slot " + slot + (had ? " deleted" : " was empty") + "; it exists now: " + CSaveManager.SaveExists(slot));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RestoreSaves()
        {
            // Puts Steam Cloud back as the newest backupsaves found it: each file of the backup is written back and read
            // again to check it, and a save file that was not in Steam Cloud when the backup was made is deleted. Nothing
            // happens without a backup.
            if (!SteamManager.Initialized)
            {
                Log.Warn("restoresaves: Steam is not running");
                return;
            }
            string dir = NewestSaveBackup(SaveBackupRoot);
            if (dir == null)
            {
                Log.Warn("restoresaves: no backup in " + SaveBackupRoot + " (run backupsaves first)");
                return;
            }
            Log.Info("restoresaves: from " + dir);
            foreach (string name in SaveFiles)
            {
                string file = Path.Combine(dir, name);
                if (!File.Exists(file))
                {
                    if (!Steamworks.SteamRemoteStorage.FileExists(name)) continue;
                    if (BackupSaysAbsent(dir, name))
                    {
                        Log.Info("restoresaves: " + name + " deleted (not in Steam Cloud when the backup was made): " + Steamworks.SteamRemoteStorage.FileDelete(name));
                    }
                    else
                    {
                        Log.Warn("restoresaves: " + name + " kept: the backup does not have it, and does not say it was missing (" + BackupCompleteFile + ")");
                    }
                    continue;
                }
                byte[] data = File.ReadAllBytes(file);
                bool written = Steamworks.SteamRemoteStorage.FileWrite(name, data, data.Length);
                var check = new byte[data.Length];
                bool same = written && Steamworks.SteamRemoteStorage.GetFileSize(name) == data.Length
                            && Steamworks.SteamRemoteStorage.FileRead(name, check, data.Length) == data.Length;
                for (int i = 0; same && i < data.Length; i++) same = check[i] == data[i];
                if (same) Log.Info("restoresaves: " + name + ", " + data.Length + " bytes, the same as the backup");
                else Log.Warn("restoresaves: " + name + " could not be put back (written: " + written + ")");
            }
            Log.Info("restoresaves: done; the game reads the saves again when the main menu opens");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ListStats()
        {
            // Read only: each statistic as Steam has it now, to compare before and after a test.
            if (!SteamManager.Initialized)
            {
                Log.Warn("stats: Steam is not running");
                return;
            }
            foreach (string name in StatNames(CStatsManager.Achievements))
            {
                int value;
                bool known = Steamworks.SteamUserStats.GetStat(name, out value);
                Log.Info("stat " + name + " = " + (known ? value.ToString(CultureInfo.InvariantCulture) : "(not known to Steam)"));
            }
            Log.Info("stats: done");
        }

        /// <summary>The game's name of a statistic (StatNames), in any case; null when the game has no such statistic.</summary>
        internal static string StatName(IEnumerable<Achievement> achievements, string name)
        {
            foreach (string s in StatNames(achievements))
            {
                if (string.Equals(s, name, StringComparison.OrdinalIgnoreCase)) return s;
            }
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SetStat(string name, int value)
        {
            // Sets one statistic in Steam, for one a test game changed. On purpose, so it is written also with the
            // sandbox on (straight through Steam, not the game). Steam refuses a value its rules for the statistic do
            // not allow (one that may only go up, or past its limits): the statistic then stays as it was.
            if (!SteamManager.Initialized)
            {
                Log.Warn("setstat: Steam is not running");
                return;
            }
            string found = StatName(CStatsManager.Achievements, name);
            if (found == null)
            {
                Log.Warn("setstat: the game has no statistic " + name + " (\"stats\" lists them)");
                return;
            }
            int old;
            if (!Steamworks.SteamUserStats.GetStat(found, out old))
            {
                Log.Warn("setstat: Steam does not know " + found + " yet; try again in a moment");
                return;
            }
            if (old == value)
            {
                Log.Info("setstat: " + found + " is " + value + " already; nothing changed");
                return;
            }
            bool set = Steamworks.SteamUserStats.SetStat(found, value);
            bool stored = set && Steamworks.SteamUserStats.StoreStats();
            int now;
            Steamworks.SteamUserStats.GetStat(found, out now);
            string line = "setstat: " + found + " " + old + " -> " + now + " (set: " + set + ", sent to Steam: " + stored + ")";
            if (now == value) Log.Info(line);
            else Log.Warn(line + "; Steam did not take " + value);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ClearAchievement(string id)
        {
            // Locks an achievement again in Steam, for one a test unlocked. On purpose, so it is written also with the
            // sandbox on (straight through Steam, not the game).
            if (!SteamManager.Initialized)
            {
                Log.Warn("clearachievement: Steam is not running");
                return;
            }
            string found = AchievementId(CStatsManager.Achievements, id);
            if (found == null)
            {
                Log.Warn("clearachievement: the game has no achievement " + id + " (\"achievements\" lists them)");
                return;
            }
            bool had;
            if (!Steamworks.SteamUserStats.GetAchievement(found, out had))
            {
                Log.Warn("clearachievement: Steam does not know " + found + " yet; try again in a moment");
                return;
            }
            if (!had)
            {
                Log.Info("clearachievement: " + found + " is not unlocked; nothing changed");
                return;
            }
            bool cleared = Steamworks.SteamUserStats.ClearAchievement(found);
            bool stored = Steamworks.SteamUserStats.StoreStats();
            Steamworks.SteamUserStats.GetAchievement(found, out had);
            Log.Info("clearachievement: " + found + (had ? " is still unlocked" : " is locked again") + " (cleared: " + cleared + ", sent to Steam: " + stored + ")");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SetBestScore(string key, int score)
        {
            // Changes one best score in meta.dat in Steam Cloud, for one a test game changed, through the game's own
            // reading and writing of the file: the rest of it stays as it was. On purpose, so also with the sandbox on.
            if (!SteamManager.Initialized)
            {
                Log.Warn("bestscore: Steam is not running");
                return;
            }
            if (!Steamworks.SteamRemoteStorage.FileExists("meta.dat"))
            {
                Log.Warn("bestscore: there is no meta.dat in Steam Cloud; nothing changed");
                return;
            }
            CSaveManager.LoadMeta();
            int old = CSaveManager.GetInt(key, -1);
            if (old < 0)
            {
                CSaveManager.DeleteAll();
                Log.Warn("bestscore: meta.dat has no " + key + "; nothing changed");
                return;
            }
            CSaveManager.SetInt(key, score);
            using (Patches.TestSandbox.Allow()) CSaveManager.SaveMeta();
            CSaveManager.LoadMeta();
            int now = CSaveManager.GetInt(key, -1);
            CSaveManager.DeleteAll();
            // The game keeps the best scores in memory too: the Achievements screen shows them, and the next save
            // writes them. The main menu reads them again from the file; until then they are set here.
            if (key == "EasyScore") CGameManager.mnEasyScore = now;
            else if (key == "MedScore") CGameManager.mnMediumScore = now;
            else if (key == "HardScore") CGameManager.mnHardScore = now;
            if (now == score) Log.Info("bestscore: " + key + " " + old + " -> " + now);
            else Log.Warn("bestscore: " + key + " could not be written; meta.dat has " + now);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ListSteamAchievements()
        {
            // Read only: Steam's own list (id, name, description in Steam's language).
            for (uint i = 0; i < Steamworks.SteamUserStats.GetNumAchievements(); i++)
            {
                string sid = Steamworks.SteamUserStats.GetAchievementName(i);
                Log.Info("steam " + sid + " | " + Steamworks.SteamUserStats.GetAchievementDisplayAttribute(sid, "name") + " | " + Steamworks.SteamUserStats.GetAchievementDisplayAttribute(sid, "desc"));
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ShowAchievementProgress(string id, int progress)
        {
            // Shows Steam's progress pop-up for an achievement (changes nothing): Steam then reports it, which checks
            // that the mod hears Steam's reports and says them.
            Log.Info("IndicateAchievementProgress " + id + " " + progress + "/100: " + Steamworks.SteamUserStats.IndicateAchievementProgress(id, (uint)progress, 100));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void DumpCards()
        {
            var sb = new StringBuilder();
            foreach (StatsCardBase c in CStatsManager.AllHouseCards) sb.Append(CardLine(c)).Append('\n');
            CardData data = CStatsManager.Data;
            if (data != null && data.WanderingZombies != null)
            {
                foreach (StatsEnemy z in data.WanderingZombies) sb.Append("WANDERING ").Append(CardLine(z)).Append('\n');
            }
            foreach (StatsEquipmentBase e in CStatsManager.GetAllEquipment)
            {
                var effects = new List<string>();
                if (e.CardEffects != null) foreach (CardEffect ce in e.CardEffects) effects.Add(ce.IType + "/" + ce.IAbility + "/" + ce.IStat);
                sb.Append("EQUIP ").Append(e.Name).Append(" | ").Append(e.Code).Append(" | uses ").Append(e.Uses).Append(" | cats ").Append(e.CATS)
                  .Append(" | new ").Append(e.New).Append(" | ").Append(string.Join(",", effects.ToArray())).Append('\n');
            }
            foreach (string code in new[] { "C", "D", "G", "H", "W", "S" })
            {
                StatsEquipmentType t = CStatsManager.GetEquipmentTypeFromCode(code);
                if (t != null) sb.Append("TYPE ").Append(code).Append(" | ").Append(t.Name).Append(" | ").Append(t.Cost).Append('\n');
            }
            File.WriteAllText(Path.Combine(Entry.ModDir, "cards.txt"), sb.ToString(), new UTF8Encoding(false));
            Log.Info("Wrote cards.txt");
        }

        private static string CardLine(StatsCardBase c)
        {
            var effects = new List<string>();
            var enemy = c as StatsEnemy;
            if (enemy != null && enemy.EncounterEffects != null) foreach (CombatEffect e in enemy.EncounterEffects) effects.Add("enc:" + e.TType + "=" + e.TValue);
            if (enemy != null && enemy.MeleeEffects != null) foreach (CombatEffect e in enemy.MeleeEffects) effects.Add("melee:" + e.TType + "=" + e.TValue);
            if (enemy != null && enemy.DeathEffects != null) foreach (CombatEffect e in enemy.DeathEffects) effects.Add("death:" + e.TType + "=" + e.TValue);
            var trap = c as StatsTrap;
            if (trap != null && trap.TrapEffects != null) foreach (CombatEffect e in trap.TrapEffects) effects.Add("trap:" + e.TType + "=" + e.TValue);
            return c.Identifier + " | " + c.Class + " | " + c.Type + " | " + c.Name + " | back " + c.CardBack + " | rating " + c.Rating + " | escape " + c.Escape
                   + " | n " + c.NumberAppearing + " | " + string.Join(",", effects.ToArray());
        }

        /// <summary>Puts a house card on top of the current deck and lays it face down (only while a card is face down).</summary>
        private static void ForceCard(string id)
        {
            if (!G.InGame || G.Game.meGameState != EGameState.GS_PreAction)
            {
                Log.Warn("card: only while a card lies face down");
                return;
            }
            CGame g = G.Game;
            // The exact id or name first; any case only when nothing matches exactly.
            StatsCardBase card = CStatsManager.AllHouseCards.Find(c => c.Identifier == id || c.Name == id)
                                 ?? CStatsManager.AllHouseCards.Find(c => Is(c.Identifier, id) || Is(c.Name, id));
            if (card == null)
            {
                Log.Warn("card: no card " + id + " (dumpcards lists them)");
                return;
            }
            // The current face-down card goes back into the deck under the forced one.
            g.mlCurrentDeck.Remove(card);
            g.mlCurrentDeck.Insert(0, card);
            g.GameState = EGameState.GS_SetCard;
            Log.Info("Card on top: " + card.Identifier);
        }

        private static void Give(string name)
        {
            if (!G.InGame)
            {
                Log.Warn("give: no game in progress");
                return;
            }
            StatsEquipmentBase e = CStatsManager.GetAllEquipment.Find(x => x.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0
                                                                          || G.Text(x.Name).IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
            if (e == null)
            {
                Log.Warn("give: no equipment " + name);
                return;
            }
            G.Game.Equipment.Add(new WeaponInfo(e));
            Log.Info("Gave " + e.Name);
        }
    }
}
