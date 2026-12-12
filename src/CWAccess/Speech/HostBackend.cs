using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace CWAccess.Speech
{
    /// <summary>The running helper as HostBackend uses it; tests put their own in its place.</summary>
    internal interface IHelperProcess
    {
        /// <summary>Sends one line (without its line break) to the helper's input; throws when the helper has gone.</summary>
        void Send(string line);

        bool HasExited { get; }

        /// <summary>Its exit code once it has exited (waits a moment for the exit to finish); -1 when not known.</summary>
        int ExitCode { get; }

        /// <summary>Closes its input, which ends it, and ends it outright if it is still there half a second later.</summary>
        void End();
    }

    /// <summary>
    /// Speech for everything that is not NVDA: a small helper process (CWAccess.SpeechHost.exe,
    /// part of this mod) that uses the JAWS API when JAWS runs and Windows SAPI otherwise.
    /// The game's old Mono runtime cannot use System.Speech or COM itself, so the helper does it.
    /// <para>
    /// Protocol: one UTF-8 line per command on its input: "S text" (interrupt), "Q text" (queue), "X" (stop), "?" (which
    /// voice). The helper reports on its error output: "voice jaws", "voice sapi", or "voice none: reasons" when nothing
    /// can speak, at the start, whenever its voice changes and when asked; "error message" when a line failed.
    /// A helper without a voice is not used, so the mod falls back to NVDA, and the reason is in the log.
    /// </para>
    /// <para>
    /// When the helper ends, the next line starts a new one. A helper started MaxFailedStarts times in a row without
    /// ever finding a voice (it ends at once, or cannot start) is left alone until the player asks again: F12, or the
    /// Speech output setting.
    /// </para>
    /// </summary>
    internal sealed class HostBackend : ISpeechBackend
    {
        public const string ExeName = "CWAccess.SpeechHost.exe";

        /// <summary>Starts in a row without a voice before the helper is given up.</summary>
        public const int MaxFailedStarts = 3;

        private readonly Func<Action<string>, IHelperProcess> starter;

        // Guards everything below: reports come on the helper's reader thread, Dispose on the game thread.
        private readonly object gate = new object();
        private IHelperProcess process;
        private int generation;
        private string voice;
        private bool ended;
        private string lastVoiceReport;
        private string lastOtherReport;
        private int startsWithoutVoice;
        private bool gaveUp;
        private bool disposed;

        // Voice reports so far: a new one is the answer to "?".
        private int voiceReports;

        /// <summary>How long a new helper may take to say which voice it found, in milliseconds.</summary>
        internal int StartWait = 3000;

        /// <summary>How long a helper without a voice may take to answer "?", in milliseconds.</summary>
        internal int QueryWait = 500;

        public HostBackend(string pluginDir)
            : this(report => HelperProcess.Start(Path.Combine(pluginDir, ExeName), report))
        {
        }

        /// <summary>starter starts a helper that calls its argument with each line it reports, and with null when it has gone.</summary>
        internal HostBackend(Func<Action<string>, IHelperProcess> starter)
        {
            this.starter = starter;
        }

        public string Name => "SAPI/JAWS helper";

        public string SpokenName
        {
            get
            {
                switch (Voice)
                {
                    case "jaws":
                        return Loc.Get("speech_backend_jaws");
                    case "sapi":
                        return Loc.Get("speech_backend_sapi");
                    default:
                        return Loc.Get("speech_backend_helper");
                }
            }
        }

        /// <summary>The voice the helper last reported: "jaws", "sapi" or "none"; null before it has said.</summary>
        public string Voice
        {
            get
            {
                lock (gate) return voice;
            }
        }

        public string LastError { get; private set; }

        public bool IsAvailable()
        {
            if (!EnsureStarted()) return false;
            int before;
            lock (gate)
            {
                if (voice != "none") return true;
                before = voiceReports;
            }
            // It had no voice when it last said: ask again (JAWS may have started since). The answer comes on the
            // reader thread; wait a moment for it, so this choice already uses it. Only a voiceless helper is asked,
            // and it answers at once, so a voice in use is not held up.
            if (!Send("?")) return false;
            lock (gate)
            {
                int until = Environment.TickCount + QueryWait;
                while (voiceReports == before && !ended)
                {
                    int left = until - Environment.TickCount;
                    if (left <= 0) break;
                    Monitor.Wait(gate, left);
                }
                return !ended && voice != "none";
            }
        }

        public bool Speak(string text, bool interrupt)
        {
            // Nothing would be heard: another voice says the line instead.
            if (Voice == "none") return false;
            return Send((interrupt ? "S " : "Q ") + OneLine(text));
        }

        public void Stop()
        {
            Send("X");
        }

        public bool Braille(string text)
        {
            return false;
        }

        public void Retry()
        {
            lock (gate)
            {
                startsWithoutVoice = 0;
                gaveUp = false;
            }
        }

        public void Dispose()
        {
            IHelperProcess p;
            lock (gate)
            {
                disposed = true;
                p = process;
                process = null;
                // Its last words are not news any more.
                generation++;
                Monitor.PulseAll(gate);
            }
            if (p != null) p.End();
        }

        /// <summary>The text as one line of the protocol: every kind of line break becomes a space.</summary>
        internal static string OneLine(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') continue;
                bool lineBreak = c == '\r' || c == '\n' || c == '\0' || c == (char)0x85 || c == (char)0x2028 || c == (char)0x2029;
                sb.Append(lineBreak ? ' ' : c);
            }
            return sb.ToString();
        }

        private static bool Exited(IHelperProcess p)
        {
            try
            {
                return p.HasExited;
            }
            catch (Exception)
            {
                return true;
            }
        }

        /// <summary>The helper runs: started now when it is not (and not given up); false when it cannot run.</summary>
        private bool EnsureStarted()
        {
            IHelperProcess old;
            lock (gate)
            {
                if (disposed) return false;
                if (process != null && !ended && !Exited(process)) return true;
                old = process;
                process = null;
            }
            if (old != null)
            {
                Speaker.LogWarn("Speech helper ended" + ExitText(old));
                old.End();
            }
            int gen;
            bool givingUp = false;
            lock (gate)
            {
                if (disposed || gaveUp) return false;
                if (startsWithoutVoice >= MaxFailedStarts)
                {
                    gaveUp = givingUp = true;
                    gen = 0;
                }
                else
                {
                    startsWithoutVoice++;
                    gen = ++generation;
                    voice = null;
                    ended = false;
                    lastVoiceReport = null;
                }
            }
            if (givingUp)
            {
                Speaker.LogWarn("Speech helper started " + MaxFailedStarts + " times without a voice; not started again until F12 or the Speech output setting");
                return false;
            }
            IHelperProcess started;
            try
            {
                started = starter(line => OnReport(gen, line));
            }
            catch (Exception e)
            {
                LastError = e.Message;
                Speaker.LogWarn("Speech helper could not start: " + e.Message);
                return false;
            }
            lock (gate)
            {
                if (disposed || gen != generation)
                {
                    old = started;
                }
                else
                {
                    old = null;
                    process = started;
                    // A new helper says at once which voice it found: wait a moment, so that the first choice is right.
                    int until = Environment.TickCount + StartWait;
                    while (voice == null && !ended)
                    {
                        int left = until - Environment.TickCount;
                        if (left <= 0) break;
                        Monitor.Wait(gate, left);
                    }
                    // It ended at once: the next need starts it again, until it is given up.
                    if (!ended) return true;
                }
            }
            if (old != null) old.End();
            return false;
        }

        private static string ExitText(IHelperProcess p)
        {
            int code = p.ExitCode;
            return code == -1 ? string.Empty : " (exit code " + code.ToString(CultureInfo.InvariantCulture) + ")";
        }

        private bool Send(string line)
        {
            if (!EnsureStarted()) return false;
            IHelperProcess p;
            lock (gate) p = process;
            if (p == null) return false;
            try
            {
                p.Send(line);
                return true;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                // Its input is closed: it has gone or is going. The next line starts a new one.
                lock (gate)
                {
                    if (process == p) ended = true;
                }
                return false;
            }
        }

        /// <summary>A line the helper of generation gen reported, or null when its reports ended (it has gone).</summary>
        private void OnReport(int gen, string line)
        {
            string note = null;
            bool problem = false;
            lock (gate)
            {
                if (gen != generation) return;
                if (line == null)
                {
                    ended = true;
                    Monitor.PulseAll(gate);
                    return;
                }
                line = line.Trim();
                if (line.Length == 0) return;
                if (line.StartsWith("voice ", StringComparison.Ordinal))
                {
                    voice = VoiceWord(line);
                    voiceReports++;
                    problem = voice == "none";
                    if (!problem) startsWithoutVoice = 0;
                    if (line != lastVoiceReport) note = line;
                    lastVoiceReport = line;
                    Monitor.PulseAll(gate);
                }
                else
                {
                    // "error ..." or anything else it has to say.
                    problem = true;
                    if (line != lastOtherReport) note = line;
                    lastOtherReport = line;
                }
            }
            if (note == null) return;
            if (problem) Speaker.LogWarn("Speech helper: " + note);
            else Speaker.LogInfo("Speech helper: " + note);
        }

        /// <summary>"voice none: reasons" gives "none".</summary>
        private static string VoiceWord(string line)
        {
            int start = "voice ".Length;
            int end = start;
            while (end < line.Length && char.IsLetter(line[end])) end++;
            return line.Substring(start, end - start);
        }
    }

    /// <summary>CWAccess.SpeechHost.exe, started by the mod: its input takes the commands, its error output brings its reports.</summary>
    internal sealed class HelperProcess : IHelperProcess
    {
        private readonly Process process;
        private readonly Stream input;

        private HelperProcess(Process process)
        {
            this.process = process;
            input = process.StandardInput.BaseStream;
        }

        /// <summary>Starts the helper; report gets each line it reports on a thread of its own, then null when it has gone.</summary>
        public static IHelperProcess Start(string exePath, Action<string> report)
        {
            if (!File.Exists(exePath)) throw new FileNotFoundException("Not found: " + exePath, exePath);
            var psi = new ProcessStartInfo(exePath, Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture))
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(exePath),
            };
            Process p = Process.Start(psi);
            if (p == null) throw new InvalidOperationException("The speech helper did not start");
            var helper = new HelperProcess(p);
            Stream reports = p.StandardError.BaseStream;
            var reader = new Thread(() => Read(reports, report)) { IsBackground = true, Name = "CWAccess speech helper" };
            reader.Start();
            return helper;
        }

        private static void Read(Stream reports, Action<string> report)
        {
            try
            {
                var reader = new StreamReader(reports, new UTF8Encoding(false));
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    try
                    {
                        report(line);
                    }
                    catch (Exception)
                    {
                        // Keep reading: a helper whose reports are not read would stop when its pipe is full.
                    }
                }
            }
            catch (Exception)
            {
                // The helper has gone.
            }
            report(null);
        }

        public void Send(string line)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(line + "\n");
            input.Write(bytes, 0, bytes.Length);
            input.Flush();
        }

        public bool HasExited => process.HasExited;

        public int ExitCode
        {
            get
            {
                try
                {
                    return process.WaitForExit(500) ? process.ExitCode : -1;
                }
                catch (Exception)
                {
                    return -1;
                }
            }
        }

        public void End()
        {
            try
            {
                input.Close();
            }
            catch (Exception)
            {
                // Already closed.
            }
            try
            {
                if (!process.WaitForExit(500)) process.Kill();
            }
            catch (Exception)
            {
                // Already gone.
            }
        }
    }
}
