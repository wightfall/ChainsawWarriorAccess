using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CWAccess
{
    internal interface ISetting
    {
        string Key { get; }
        string Description { get; }
        string Text { get; }
        void Load(string text);
        void Reset();
    }

    /// <summary>One option; changing Value saves the settings file.</summary>
    internal sealed class Setting<T> : ISetting
    {
        private readonly T defaultValue;
        private T value;

        public Setting(string key, T defaultValue, string description)
        {
            Key = key;
            this.defaultValue = defaultValue;
            value = defaultValue;
            Description = description;
            Settings.Register(this);
        }

        public string Key { get; }

        public string Description { get; }

        public T Default => defaultValue;

        /// <summary>
        /// Puts a value into range (a number typed by hand, for example): applied to every value read from the file
        /// and to every value set.
        /// </summary>
        public System.Func<T, T> Fix { get; set; }

        /// <summary>A number's lowest value (see Between); default(T) for other settings.</summary>
        public T Min { get; private set; }

        /// <summary>A number's highest value (see Between); default(T) for other settings.</summary>
        public T Max { get; private set; }

        public T Value
        {
            get => value;
            set
            {
                this.value = Fix != null ? Fix(value) : value;
                Settings.Save();
            }
        }

        /// <summary>
        /// The range of a number. One range for both places a number can come from: the file's value is brought into
        /// it, and F2 goes from its lowest to its highest value.
        /// </summary>
        public Setting<T> Between(T min, T max)
        {
            Min = min;
            Max = max;
            IComparer<T> order = Comparer<T>.Default;
            Fix = v => order.Compare(v, min) < 0 ? min : order.Compare(v, max) > 0 ? max : v;
            return this;
        }

        public void Load(string text)
        {
            try
            {
                T v = Parse(text);
                value = Fix != null ? Fix(v) : v;
            }
            catch (Exception)
            {
                // The value stays as it was: Settings.Load has just put every setting back to its default.
                Log.Warn("Bad value for " + Key + ": " + text);
            }
        }

        private static T Parse(string text)
        {
            if (typeof(T) == typeof(bool)) return (T)(object)ParseSwitch(text);
            return (T)Convert.ChangeType(text, typeof(T), System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// The mod writes True and False. People editing the file by hand also write 1 and 0, yes and no, or on and
        /// off (what F2 says), in any case; anything else is a bad value.
        /// </summary>
        private static bool ParseSwitch(string text)
        {
            switch ((text ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "true":
                case "1":
                case "yes":
                case "on":
                    return true;
                case "false":
                case "0":
                case "no":
                case "off":
                    return false;
                default:
                    throw new FormatException("Not a switch value: " + text);
            }
        }

        public void Reset()
        {
            value = defaultValue;
        }

        public string Text => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Options in CWAccess\CWAccess.ini: F2 in the game changes all of them except CommandFile, a developer switch.</summary>
    internal static class Settings
    {
        private static readonly List<ISetting> all = new List<ISetting>();

        public static IList<ISetting> All => all;

        internal static void Register(ISetting s)
        {
            all.Add(s);
        }

        // ---- Speech
        public static readonly Setting<string> Language = new Setting<string>("Language", "auto",
            "Language of the mod: auto (the system language when the mod has it), en, th, or the code of any file in CWAccess\\Languages.")
            { Fix = v => string.IsNullOrEmpty(v) ? "auto" : v };

        public static readonly Setting<string> SpeechOutput = new Setting<string>("SpeechOutput", "auto",
            "Voice of the mod: auto (NVDA when it runs, otherwise JAWS or the Windows voice through the mod's helper) or helper (the helper even when NVDA runs).")
            { Fix = v => string.Equals(v, "helper", StringComparison.OrdinalIgnoreCase) ? "helper" : "auto" };

        public static readonly Setting<bool> Braille = new Setting<bool>("Braille", true,
            "Also show what the mod says on a braille display through NVDA, even while the mod's helper speaks (Speech output set to helper).");

        public static readonly Setting<bool> SpeakRoles = new Setting<bool>("SpeakRoles", true,
            "Say the kind of control after its name (button, slider...).");

        public static readonly Setting<bool> AnnouncePosition = new Setting<bool>("AnnouncePosition", true,
            "Say where the item is in the list of the screen (for example New Game, button, 1 of 10).");

        public static readonly Setting<bool> AnnounceActions = new Setting<bool>("AnnounceActions", true,
            "Say the available choices (Shoot, Hand-to-hand, Escape...) whenever they change.");

        public static readonly Setting<bool> AnnounceDice = new Setting<bool>("AnnounceDice", true,
            "Say every dice roll, yours and the enemy's.");

        public static readonly Setting<bool> AnnounceStats = new Setting<bool>("AnnounceStats", true,
            "Say changes of wounds, endurance, venom, radiation, hand-to-hand, marksmanship, reflexes, skill and equipment points.");

        public static readonly Setting<bool> AnnounceEquipment = new Setting<bool>("AnnounceEquipment", true,
            "Say equipment you gain or lose and changes of uses and spare clips.");

        public static readonly Setting<bool> AnnounceRoom = new Setting<bool>("AnnounceRoom", true,
            "Say the room on the back of each new house card.");

        public static readonly Setting<bool> FullCardOnTurn = new Setting<bool>("FullCardOnTurn", true,
            "Read the whole card text when a card is turned over (off: only its name and kind; press C for the rest).");

        public static readonly Setting<bool> TurnCardHint = new Setting<bool>("TurnCardHint", true,
            "On the game board, say how to turn over a new card when one is waiting.");

        public static readonly Setting<int> TimeEveryMinutes = new Setting<int>("TimeEveryMinutes", 10,
            "Say the time left whenever it passes a multiple of this many minutes, 0 to 60 (0 = never).").Between(0, 60);

        public static readonly Setting<bool> ReadTutorials = new Setting<bool>("ReadTutorials", true,
            "Read the tutorial boxes that point at parts of the screen.");

        public static readonly Setting<bool> RepeatMessageOnReturn = new Setting<bool>("RepeatMessageOnReturn", true,
            "Back on the game board from a menu or card screen, say the last message again.");

        public static readonly Setting<bool> DescribeComic = new Setting<bool>("DescribeComic", true,
            "Describe each scene of the intro comic (its pictures and speech bubbles) when it starts.");

        public static readonly Setting<bool> AnnounceAchievementProgress = new Setting<bool>("AnnounceAchievementProgress", true,
            "Say Steam's progress towards an achievement (Zombie Zapper, 50 of 200). Unlocked achievements are always said.");

        // ---- Sound
        public static readonly Setting<bool> SoundCues = new Setting<bool>("SoundCues", true,
            "Play short sounds for moving, edges, cards, enemies, dice, damage and more.");

        public static readonly Setting<int> CueVolume = new Setting<int>("CueVolume", 70,
            "Overall volume of the sound cues, 0 to 100.").Between(0, 100);

        // ---- Debug
        public static readonly Setting<bool> LogSpeech = new Setting<bool>("LogSpeech", true,
            "Write everything the mod says to CWAccess.log.");

        public static readonly Setting<bool> CommandFile = new Setting<bool>("CommandFile", false,
            "Developer testing: read commands from CWAccess\\commands.txt and keep running while the window is in the background.");

        /// <summary>Volume of each sound cue (0-100), key "Cue.Name".</summary>
        public static readonly Dictionary<Audio.Cue, Setting<int>> CueVolumes = MakeCueVolumes();

        private static string path;
        private static bool loading = true;

        /// <summary>
        /// True when CWAccess.ini was there but could not be read at the start: the mod then never writes it, so the
        /// player's settings are not replaced by the defaults (changes made with F2 apply until the game closes).
        /// </summary>
        private static bool readFailed;

        /// <summary>Tries to read the file before giving up: a virus scanner or an editor can hold it for a moment.</summary>
        internal const int ReadTries = 4;

        /// <summary>Tests: what reads the file (File.ReadAllLines), so a file that cannot be read can be made up.</summary>
        internal static Func<string, string[]> ReadFile = p => File.ReadAllLines(p, Encoding.UTF8);

        /// <summary>The first lines of the file, for people who edit it by hand.</summary>
        private static readonly string[] Header =
        {
            "# Chainsaw Warrior Access settings. F2 in the game changes all of them except CommandFile, a developer switch",
            "# (see Building from source in CWAccess-README.md).",
            "# A switch is True or False (1 and 0, yes and no, on and off work too). A number out of range is brought into range.",
            "# A value the mod cannot read keeps its default, and a name it does not know is left out; CWAccess.log lists both.",
        };

        private static Dictionary<Audio.Cue, Setting<int>> MakeCueVolumes()
        {
            var d = new Dictionary<Audio.Cue, Setting<int>>();
            foreach (Audio.Cue c in Enum.GetValues(typeof(Audio.Cue)))
            {
                d[c] = new Setting<int>("Cue." + c, 100, "Volume of the " + c + " sound, 0 to 100.").Between(0, 100);
            }
            return d;
        }

        /// <summary>
        /// Reads the file. Names are matched whatever their case; a setting the file lacks, or whose value cannot be
        /// read, has its default. A name the mod does not know (a misspelling, a setting of another version) is logged
        /// and left out when the file is written again.
        /// </summary>
        public static void Load(string dir)
        {
            path = Path.Combine(dir, "CWAccess.ini");
            loading = true;
            readFailed = false;
            // The file alone decides, even when the settings were changed before (the tests load several files).
            foreach (ISetting s in all) s.Reset();
            try
            {
                string[] lines = File.Exists(path) ? ReadWithRetries(path) : null;
                if (lines != null)
                {
                    var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string raw in lines)
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";") || line.StartsWith("[")) continue;
                        int eq = line.IndexOf('=');
                        if (eq > 0) values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                    }
                    foreach (ISetting s in all)
                    {
                        if (values.TryGetValue(s.Key, out string v))
                        {
                            s.Load(v);
                            values.Remove(s.Key);
                        }
                    }
                    foreach (string unknown in values.Keys) Log.Warn("Unknown setting in CWAccess.ini, left out when it is saved: " + unknown);
                }
            }
            catch (Exception e)
            {
                // Writing now would replace the player's settings with the defaults: the file is left as it is.
                readFailed = true;
                Log.Error("Could not read settings, so CWAccess.ini is not changed until the game starts again: " + e.Message);
            }
            loading = false;
            Log.LogSpeech = LogSpeech.Value;
            if (CommandFile.Value)
            {
                try
                {
                    RunInBackground();
                }
                catch (Exception e)
                {
                    Log.Warn("Cannot keep running in the background: " + e.Message);
                }
            }
            Save();
        }

        /// <summary>The file's lines; a file still held by another program is tried again a few times.</summary>
        private static string[] ReadWithRetries(string file)
        {
            for (int i = 1; ; i++)
            {
                try
                {
                    return ReadFile(file);
                }
                catch (IOException) when (i < ReadTries)
                {
                    System.Threading.Thread.Sleep(100);
                }
            }
        }

        /// <summary>Separate so that loading settings works outside Unity too (the tests).</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void RunInBackground()
        {
            UnityEngine.Application.runInBackground = true;
        }

        /// <summary>Every option back to its default (CommandFile, a developer switch, is kept).</summary>
        public static void ResetAll()
        {
            bool cmd = CommandFile.Value;
            loading = true;
            foreach (ISetting s in all) s.Reset();
            loading = false;
            CommandFile.Load(cmd ? "True" : "False");
            Log.LogSpeech = LogSpeech.Value;
            Save();
        }

        /// <summary>Tests: every option at its default (CommandFile too) and no file to save to.</summary>
        internal static void ResetForTests()
        {
            path = null;
            loading = false;
            readFailed = false;
            ReadFile = p => File.ReadAllLines(p, Encoding.UTF8);
            foreach (ISetting s in all) s.Reset();
            Log.LogSpeech = LogSpeech.Value;
        }

        public static void Save()
        {
            if (loading || path == null || readFailed) return;
            try
            {
                var sb = new StringBuilder();
                foreach (string line in Header) sb.AppendLine(line);
                foreach (ISetting s in all)
                {
                    sb.AppendLine();
                    sb.AppendLine("# " + s.Description);
                    sb.AppendLine(s.Key + " = " + s.Text);
                }
                WriteWhole(path, sb.ToString());
            }
            catch (Exception e)
            {
                Log.Error("Could not save settings: " + e.Message);
            }
        }

        /// <summary>
        /// Writes the file through a new file next to it, so a game that stops halfway (a crash, the power going off)
        /// leaves the old settings or the new ones, never half a file. The new file is never left behind, also when the
        /// file cannot be written (a CWAccess.ini made read-only).
        /// </summary>
        internal static void WriteWhole(string file, string text)
        {
            string temp = file + ".new";
            try
            {
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                if (!File.Exists(file))
                {
                    File.Move(temp, file);
                    return;
                }
                try
                {
                    File.Replace(temp, file, null);
                }
                catch (Exception e) when (!(e is UnauthorizedAccessException))
                {
                    // A runtime without File.Replace, or a file it cannot replace (.NET refuses a read-only one with an
                    // ArgumentException): copy over the file, as before, which fails as the old saving did.
                    File.Copy(temp, file, true);
                }
            }
            finally
            {
                DeleteQuietly(temp);
            }
        }

        private static void DeleteQuietly(string file)
        {
            try
            {
                if (File.Exists(file)) File.Delete(file);
            }
            catch (Exception e)
            {
                Log.Warn("Could not delete " + file + ": " + e.Message);
            }
        }
    }
}
