using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace CWAccess
{
    /// <summary>
    /// Writes CWAccess\CWAccess.log (new file each start). Any thread may log.
    /// An error or warning that keeps coming back (one thrown every frame) is written only the first few times; after
    /// that its copies are counted, and the count is written when the log closes. The file never grows past MaxBytes.
    /// </summary>
    internal static class Log
    {
        private static StreamWriter writer;
        // The speech thread logs too: the writer is only used, opened and closed under this lock.
        private static readonly object gate = new object();

        /// <summary>How many copies of the same error or warning are written before the rest are only counted.</summary>
        internal const int RepeatsWritten = 3;

        /// <summary>At most this many different errors and warnings are counted; others are written as usual.</summary>
        private const int RepeatsTracked = 500;

        /// <summary>The largest the log may grow (16 MB); then one last line says so and the rest is dropped.</summary>
        internal static long MaxBytes = DefaultMaxBytes;
        internal const long DefaultMaxBytes = 16L * 1024 * 1024;

        // Error and warning lines written so far in this file ("Error message"), and how often each came.
        private static readonly Dictionary<string, int> repeats = new Dictionary<string, int>();
        // The lines counted and not written, in the order they first stopped being written.
        private static readonly List<string> silenced = new List<string>();
        private static long written;
        private static bool full;

        /// <summary>When on, every spoken line is also written to the log (setting LogSpeech).</summary>
        public static bool LogSpeech = true;

        /// <summary>The log file (still named after Close); null before Init and when it could not be opened.</summary>
        public static string Path { get; private set; }

        /// <summary>
        /// Starts a new log in dir. Called again for the same folder it keeps writing to the open file, so nothing
        /// logged so far is lost; for another folder it closes the old file first, and when the new one cannot be
        /// written (a read-only folder, a file in use) there is no log. Without a folder (null) nothing changes.
        /// </summary>
        public static void Init(string dir)
        {
            lock (gate)
            {
                string file;
                try
                {
                    file = System.IO.Path.Combine(dir, "CWAccess.log");
                }
                catch (Exception)
                {
                    return;
                }
                if (writer != null && string.Equals(file, Path, StringComparison.OrdinalIgnoreCase)) return;
                CloseWriter();
                try
                {
                    writer = new StreamWriter(file, false, new UTF8Encoding(false)) { AutoFlush = true };
                    Path = file;
                    written = 0;
                    full = false;
                }
                catch (Exception)
                {
                    // The mod runs without a log.
                    writer = null;
                    Path = null;
                }
            }
        }

        private static void Write(string level, string msg)
        {
            lock (gate)
            {
                if (writer == null) return;
                if (level == "Error" || level == "Warn")
                {
                    string key = level + " " + msg;
                    int seen;
                    if (repeats.TryGetValue(key, out seen))
                    {
                        repeats[key] = ++seen;
                        if (seen > RepeatsWritten) return;
                        if (seen == RepeatsWritten)
                        {
                            silenced.Add(key);
                            WriteLine(level, msg);
                            WriteLine(level, "The line above keeps coming back: its next copies are counted, not written, until the game closes.");
                            return;
                        }
                    }
                    else if (repeats.Count < RepeatsTracked)
                    {
                        repeats[key] = 1;
                    }
                }
                WriteLine(level, msg);
            }
        }

        /// <summary>Writes one line (under the lock); past MaxBytes only the line that says the log is full.</summary>
        private static void WriteLine(string level, string msg, bool always = false)
        {
            if (writer == null || (full && !always)) return;
            try
            {
                // The time is taken under the lock, so the lines of all threads are in the order of their times.
                // Invariant: the scripts that read the log count on "HH:mm:ss.fff " (13 characters) before each line.
                string line = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " [" + level + "] " + msg;
                long bytes = Encoding.UTF8.GetByteCount(line) + writer.NewLine.Length;
                if (!always && written + bytes > MaxBytes)
                {
                    full = true;
                    line = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " [Warn] The log is full ("
                        + (MaxBytes / 1024) + " KB): nothing more is written until the game is started again.";
                    bytes = Encoding.UTF8.GetByteCount(line) + writer.NewLine.Length;
                }
                writer.WriteLine(line);
                written += bytes;
            }
            catch (Exception)
            {
                // Disk full or file locked: logging is optional.
            }
        }

        /// <summary>
        /// Before the file closes: how many more times each line that stopped being written came back. Written even
        /// when the log is full, so the last lines of the file say which error filled it.
        /// </summary>
        private static void WriteRepeatCounts()
        {
            foreach (string key in silenced)
            {
                int more = repeats[key] - RepeatsWritten;
                if (more <= 0) continue;
                int space = key.IndexOf(' ');
                string level = key.Substring(0, space), msg = key.Substring(space + 1);
                int lineEnd = msg.IndexOfAny(new[] { '\r', '\n' });
                if (lineEnd >= 0) msg = msg.Substring(0, lineEnd);
                if (msg.Length > 200) msg = msg.Substring(0, 200) + "...";
                WriteLine(level, "Came back " + more + (more == 1 ? " more time" : " more times") + ", not written: " + msg, true);
            }
        }

        public static void Info(string msg)
        {
            Write("Info", msg);
        }

        public static void Warn(string msg)
        {
            Write("Warn", msg);
        }

        public static void Error(string msg)
        {
            Write("Error", msg);
        }

        public static void Speech(string msg)
        {
            if (LogSpeech) Write("say", msg);
        }

        /// <summary>Closes the file; whatever is logged afterwards is dropped (until Init).</summary>
        public static void Close()
        {
            lock (gate)
            {
                CloseWriter();
            }
        }

        /// <summary>Tests: no log file open and speech logged again (the setting's default).</summary>
        internal static void ResetForTests()
        {
            lock (gate)
            {
                CloseWriter();
                Path = null;
            }
            LogSpeech = true;
            MaxBytes = DefaultMaxBytes;
        }

        private static void CloseWriter()
        {
            if (writer != null) WriteRepeatCounts();
            repeats.Clear();
            silenced.Clear();
            written = 0;
            full = false;
            try
            {
                if (writer != null) writer.Close();
            }
            catch (Exception)
            {
                // Shutting down.
            }
            writer = null;
        }
    }
}
