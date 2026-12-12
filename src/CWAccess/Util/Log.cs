using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace CWAccess
{
    /// <summary>Writes CWAccess\CWAccess.log (new file each start). Any thread may log.</summary>
    internal static class Log
    {
        private static StreamWriter writer;
        // The speech thread logs too: the writer is only used, opened and closed under this lock.
        private static readonly object gate = new object();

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
                try
                {
                    // The time is taken under the lock, so the lines of all threads are in the order of their times.
                    // Invariant: the scripts that read the log count on "HH:mm:ss.fff " (13 characters) before each line.
                    writer.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " [" + level + "] " + msg);
                }
                catch (Exception)
                {
                    // Disk full or file locked: logging is optional.
                }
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
        }

        private static void CloseWriter()
        {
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
