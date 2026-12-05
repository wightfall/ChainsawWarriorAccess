using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CWAccess.SpeechHost
{
    /// <summary>A voice the helper can speak with (JAWS, SAPI); tests use their own.</summary>
    internal interface IHostVoice
    {
        /// <summary>Its name in the reports: "jaws" or "sapi".</summary>
        string Name { get; }

        /// <summary>Whether it can speak now; when not, why (it goes to the mod's log).</summary>
        bool Ready(out string problem);

        void Speak(string text, bool interrupt);

        void Stop();
    }

    /// <summary>
    /// Carries out the mod's commands with the first voice that can speak (JAWS while it runs, else SAPI), and reports
    /// on the error output which voice that is: "voice jaws", "voice sapi", or "voice none: reasons" when nothing can
    /// speak, so the mod logs it and speaks with NVDA (or says why it is silent) instead of talking into the void.
    /// A report is written at the start, whenever the voice changes, and when the mod asks ("?"). A line that fails is
    /// reported as "error message" (the same error once) and later lines are still said.
    /// </summary>
    internal sealed class VoiceHost
    {
        private readonly TextWriter reports;
        private readonly IHostVoice[] voices;
        private IHostVoice speaking;
        private string lastReport;
        private string lastError;

        public VoiceHost(TextWriter reports, params IHostVoice[] voices)
        {
            this.reports = reports;
            this.voices = voices;
        }

        /// <summary>Reports the voice, then carries out every line until "QUIT" or the end of the input.</summary>
        public void Run(TextReader input)
        {
            Report(true);
            while (true)
            {
                string line;
                try
                {
                    line = input.ReadLine();
                }
                catch (IOException)
                {
                    // The mod has gone.
                    line = null;
                }
                if (!Handle(line)) return;
            }
        }

        /// <summary>Carries out one line from the mod; false when the helper should end.</summary>
        public bool Handle(string line)
        {
            HostCommand c = HostProtocol.Parse(line);
            if (c.Kind == HostCommandKind.Quit) return false;
            try
            {
                switch (c.Kind)
                {
                    case HostCommandKind.Status:
                        Report(true);
                        break;
                    case HostCommandKind.Stop:
                        {
                            IHostVoice v = Report(false);
                            if (v != null) v.Stop();
                            break;
                        }
                    case HostCommandKind.Speak:
                        Say(c.Text, c.Interrupt);
                        break;
                }
            }
            catch (Exception e)
            {
                // A failed line must not stop later speech; the mod logs why.
                Error(e.Message);
            }
            return true;
        }

        private void Say(string text, bool interrupt)
        {
            IHostVoice v = Report(false);
            if (v == null) return;
            if (text.Length == 0)
            {
                // Nothing to say: an interrupt only cuts off what is being said.
                if (interrupt) v.Stop();
                return;
            }
            v.Speak(text, interrupt);
        }

        /// <summary>The voice to speak with now, or null; its report is written when it changed, or always.</summary>
        private IHostVoice Report(bool always)
        {
            IHostVoice found = null;
            var problems = new List<string>();
            foreach (IHostVoice v in voices)
            {
                if (v.Ready(out string problem))
                {
                    found = v;
                    break;
                }
                if (!string.IsNullOrEmpty(problem)) problems.Add(problem);
            }
            if (speaking != null && found != speaking)
            {
                // Another voice takes over: the old one stops, so two voices never talk at once.
                try
                {
                    speaking.Stop();
                }
                catch (Exception)
                {
                    // Gone already (JAWS closed).
                }
            }
            speaking = found;
            string report = found != null ? "voice " + found.Name : "voice none: " + (problems.Count > 0 ? string.Join("; ", problems.ToArray()) : "no voice");
            if (always || report != lastReport) Write(report);
            lastReport = report;
            return found;
        }

        private void Error(string message)
        {
            string line = "error " + message;
            if (line == lastError) return;
            lastError = line;
            Write(line);
        }

        private void Write(string line)
        {
            try
            {
                reports.WriteLine(OneLine(line));
                reports.Flush();
            }
            catch (Exception)
            {
                // The mod has gone or does not read the reports.
            }
        }

        /// <summary>A report is one line: line breaks in a message become spaces.</summary>
        internal static string OneLine(string text)
        {
            var sb = new StringBuilder(text.Length);
            foreach (char c in text) sb.Append(c == '\r' || c == '\n' ? ' ' : c);
            return sb.ToString();
        }
    }
}
