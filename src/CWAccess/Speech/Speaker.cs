using System;
using System.Collections.Generic;
using System.Threading;

namespace CWAccess.Speech
{
    /// <summary>
    /// Front door for all speech. Picks NVDA when it runs, otherwise the SAPI/JAWS helper,
    /// keeps a history of everything spoken and lets callers queue or interrupt.
    /// <para>
    /// Every call into the screen reader runs on a speech thread of its own. NVDA's controller calls wait until NVDA
    /// has handled them; when NVDA is busy with a key the game also got (Shift silences speech, Tab makes NVDA look at
    /// the focused window, which is the game) the game would stand still meanwhile, sometimes for seconds.
    /// </para>
    /// </summary>
    internal static class Speaker
    {
        private static readonly NvdaBackend nvda = new NvdaBackend();
        private static HostBackend host;
        private static volatile ISpeechBackend current;
        private static string lastSpoken = string.Empty;
        private static float lastSpokenTime;

        // Shared with the speech thread; guarded by gate.
        private static readonly object gate = new object();
        private static readonly SpeechQueue queue = new SpeechQueue();
        private static bool detectRequested;
        private static bool quit;
        private static Thread worker;
        private static volatile bool forceHost;
        private static volatile bool announceBackend;
        private static bool chosen;

        public const int HistorySize = 100;

        /// <summary>How often the speech thread checks whether NVDA was started or closed.</summary>
        private const int CheckMilliseconds = 5000;

        /// <summary>Everything spoken, newest last.</summary>
        public static readonly List<string> History = new List<string>();

        public static string BackendName
        {
            get
            {
                ISpeechBackend b = current;
                return b != null ? b.Name : "none";
            }
        }

        public static void Initialize(string pluginDir)
        {
            nvda.Load(pluginDir);
            host = new HostBackend(pluginDir);
            // The first choice is made before the game shows anything, so the first line already has a voice.
            Choose();
            worker = new Thread(Run) { IsBackground = true, Name = "CWAccess speech" };
            worker.Start();
        }

        /// <summary>Testing: "host" uses the SAPI/JAWS helper even when NVDA runs; anything else goes back to automatic.</summary>
        public static void Force(string which)
        {
            forceHost = which == "host";
            Detect(announce: true);
        }

        /// <summary>Choose the backend again (NVDA may have been started or closed); says the result when announce.</summary>
        public static void Detect(bool announce = false)
        {
            lock (gate)
            {
                detectRequested = true;
                if (announce) announceBackend = true;
                Monitor.Pulse(gate);
            }
        }

        /// <summary>Tests: nothing said or waiting, no voice change asked for.</summary>
        internal static void ResetForTests()
        {
            History.Clear();
            lastSpoken = string.Empty;
            lastSpokenTime = 0f;
            lock (gate)
            {
                queue.Clear();
                detectRequested = false;
            }
            forceHost = false;
            announceBackend = false;
        }

        /// <summary>Called every frame on the game thread: says which voice is in use after F12.</summary>
        public static void Tick(float now)
        {
            if (!announceBackend) return;
            lock (gate)
            {
                // Still choosing: wait for the speech thread.
                if (detectRequested) return;
                announceBackend = false;
            }
            Say(Loc.Get("speech_using", BackendName));
        }

        /// <summary>Speak text, cutting off whatever is being said.</summary>
        public static void Say(string text)
        {
            Output(text, true);
        }

        /// <summary>Speak text after whatever is being said.</summary>
        public static void Queue(string text)
        {
            Output(text, false);
        }

        public static void Output(string text, bool interrupt)
        {
            text = TextUtil.Clean(text);
            if (string.IsNullOrEmpty(text)) return;
            float now = Clock.Now;
            // The game sometimes sets the same text twice in one frame; say it once.
            if (!interrupt && text == lastSpoken && now - lastSpokenTime < 0.3f) return;
            lastSpoken = text;
            lastSpokenTime = now;
            History.Add(text);
            if (History.Count > HistorySize) History.RemoveAt(0);
            Log.Speech(text);
            lock (gate)
            {
                queue.Add(text, interrupt);
                Monitor.Pulse(gate);
            }
        }

        public static void Stop()
        {
            lock (gate)
            {
                queue.Stop();
                Monitor.Pulse(gate);
            }
        }

        public static void Shutdown()
        {
            lock (gate)
            {
                quit = true;
                queue.Clear();
                Monitor.Pulse(gate);
            }
            try
            {
                if (worker != null) worker.Join(500);
            }
            catch (Exception)
            {
                // Shutting down.
            }
            if (host != null) host.Dispose();
        }

        /// <summary>The speech thread: says what is queued, and every few seconds checks whether NVDA came or went.</summary>
        private static void Run()
        {
            int nextCheck = Environment.TickCount + CheckMilliseconds;
            while (true)
            {
                SpeechCommand command = default(SpeechCommand);
                bool have;
                bool detect;
                lock (gate)
                {
                    while (!quit && !detectRequested && queue.Count == 0)
                    {
                        int wait = nextCheck - Environment.TickCount;
                        if (wait <= 0) break;
                        Monitor.Wait(gate, wait);
                    }
                    if (quit) return;
                    detect = detectRequested;
                    have = !detect && queue.TryTake(out command);
                }
                try
                {
                    if (detect)
                    {
                        Choose();
                        lock (gate) detectRequested = false;
                        nextCheck = Environment.TickCount + CheckMilliseconds;
                    }
                    else if (have)
                    {
                        Perform(command);
                    }
                    else if (Environment.TickCount - nextCheck >= 0)
                    {
                        nextCheck = Environment.TickCount + CheckMilliseconds;
                        Recheck();
                    }
                }
                catch (Exception e)
                {
                    Log.Error("Speech thread: " + e.Message);
                }
            }
        }

        private static void Perform(SpeechCommand command)
        {
            ISpeechBackend b = current;
            if (b == null) return;
            if (command.Text == null)
            {
                if (command.Cancel) b.Stop();
                return;
            }
            if (b.Speak(command.Text, command.Cancel)) return;
            // The screen reader went away: find another voice and say the line there.
            Choose();
            b = current;
            if (b != null) b.Speak(command.Text, command.Cancel);
        }

        /// <summary>The SAPI/JAWS helper speaks even while NVDA runs (the Speech output setting, or the "speech host" command).</summary>
        private static bool PreferHost => forceHost || Settings.SpeechOutput.Value == "helper";

        /// <summary>NVDA started or closed while playing (or the helper stopped): switch voices.</summary>
        private static void Recheck()
        {
            ISpeechBackend b = current;
            if (PreferHost)
            {
                if (b != host) Choose();
                return;
            }
            bool nvdaUp = nvda.IsAvailable();
            if (nvdaUp != (b == nvda)) Choose();
        }

        private static void Choose()
        {
            ISpeechBackend next;
            if (PreferHost && host != null && host.IsAvailable()) next = host;
            else if (nvda.IsAvailable()) next = nvda;
            else if (host != null && host.IsAvailable()) next = host;
            else next = null;
            bool changed = !chosen || next != current;
            current = next;
            chosen = true;
            if (changed) Log.Info("Speech backend: " + BackendName);
        }
    }
}
