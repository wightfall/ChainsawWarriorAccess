using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace CWAccess.Installer
{
    /// <summary>
    /// The setup's own log, for bug reports and translators: what quiet mode did and why it stopped (it has no window,
    /// and its printed lines are seen only when they are redirected), the lines of a translation the setup cannot use
    /// (English is shown for them), and problems the setup got past. Kept in %TEMP%\CWAccess-Setup.log, each run added
    /// at the end. Writing it never stops the setup.
    /// </summary>
    public static class SetupLog
    {
        /// <summary>A log grown longer than this is started afresh.</summary>
        private const long MaxSize = 256 * 1024;

        private static readonly object Gate = new object();
        private static readonly List<string> written = new List<string>();
        private static string file;
        private static bool begun;

        public static string DefaultPath => Path.Combine(Path.GetTempPath(), "CWAccess-Setup.log");

        /// <summary>The log file; null puts it back in its usual place. Tests point it into their own folder.</summary>
        public static string FilePath
        {
            get
            {
                lock (Gate) return file ?? DefaultPath;
            }

            set
            {
                lock (Gate)
                {
                    file = value;
                    begun = false;
                    written.Clear();
                }
            }
        }

        /// <summary>The lines written in this run (since the file was last chosen), oldest first.</summary>
        public static string[] Lines
        {
            get
            {
                lock (Gate) return written.ToArray();
            }
        }

        /// <summary>
        /// The time now in format, always in the Gregorian calendar: with Windows set to Thai, DateTime.ToString writes the
        /// Buddhist year (2569 for 2026), and a bug report's log must say when it was written in the same calendar
        /// everywhere.
        /// </summary>
        public static string Stamp(string format)
        {
            return DateTime.Now.ToString(format, CultureInfo.InvariantCulture);
        }

        public static void Write(string line)
        {
            lock (Gate)
            {
                written.Add(line ?? string.Empty);
                try
                {
                    string path = file ?? DefaultPath;
                    var sb = new StringBuilder();
                    if (!begun)
                    {
                        begun = true;
                        var info = new FileInfo(path);
                        if (info.Exists && info.Length > MaxSize) info.Delete();
                        sb.Append(Environment.NewLine).Append("Chainsaw Warrior Access Setup ")
                          .Append(Versions.Show(typeof(SetupLog).Assembly.GetName().Version)).Append(", ")
                          .Append(Stamp("yyyy-MM-dd HH:mm:ss")).Append(", arguments: ")
                          .Append(string.Join(" ", Environment.GetCommandLineArgs().Skip(1).ToArray())).Append(Environment.NewLine);
                    }
                    sb.Append(Stamp("HH:mm:ss")).Append(' ').Append(line).Append(Environment.NewLine);
                    File.AppendAllText(path, sb.ToString(), new UTF8Encoding(false));
                }
                catch (Exception)
                {
                    // Logging is optional: a full disk or a locked file must not stop the setup.
                }
            }
        }

        /// <summary>Logs the lines of the game folder's language file that the setup cannot use (it shows them in English).</summary>
        public static void CheckLanguage(string gameDir, string code)
        {
            if (gameDir == null) return;
            foreach (string problem in new ModInstaller(gameDir).UnusableSetupTexts(code))
            {
                Write("Setup text not used, English is shown instead: " + code + ".txt, " + problem);
            }
        }
    }
}
