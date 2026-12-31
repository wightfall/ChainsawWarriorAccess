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
    /// the focused window, which is the game) the game would stand still meanwhile, sometimes for seconds. Choosing a
    /// voice (which may start the helper) happens on that thread too. The speech thread never touches Unity: its clock
    /// is Environment.TickCount, never Clock.Now.
    /// </para>
    /// </summary>
    internal static class Speaker
    {
        private static ISpeechBackend nvda = new NvdaBackend();
        private static ISpeechBackend host;
        private static volatile ISpeechBackend current;

        // NVDA answered at the last choice: while the helper speaks, NVDA's braille display still shows the lines.
        private static volatile bool nvdaRunning;
        private static string lastSpoken = string.Empty;
        private static float lastSpokenTime;

        // Shared with the speech thread; guarded by gate.
        private static readonly object gate = new object();
        private static readonly SpeechQueue queue = new SpeechQueue();

        // Voice choices asked for (the start, F12, the Speech output setting) and how many the speech thread has made.
        // A request made while it is choosing is not lost, and F12 is answered only after its own choice.
        private static int choicesAsked;
        private static int choicesMade;
        private static bool quit;
        private static Thread worker;
        private static volatile bool forceHost;
        private static volatile bool announceBackend;

        // The speech thread's own (or the test's, when it runs the work).
        private static bool chosen;
        private static int nextCheck;

        public const int HistorySize = 100;

        /// <summary>How many lines were given to say so far: tells whether a key press said something.</summary>
        internal static int Lines { get; private set; }

        /// <summary>How often the speech thread checks whether NVDA was started or closed.</summary>
        internal const int CheckMilliseconds = 5000;

        /// <summary>How long Shutdown waits for the speech thread: a screen reader stuck in a call must not keep the game open.</summary>
        internal const int ShutdownMilliseconds = 500;

        /// <summary>Everything spoken, newest last.</summary>
        public static readonly List<string> History = new List<string>();

        /// <summary>Tests: the speech thread's clock in milliseconds, instead of Environment.TickCount.</summary>
        internal static Func<int> TicksForTests;

        /// <summary>Tests: also gets every line the speech code writes to the log.</summary>
        internal static Action<string> LoggedForTests;

        /// <summary>The voice in use, in English, for the log.</summary>
        public static string BackendName
        {
            get
            {
                ISpeechBackend b = current;
                return b != null ? b.Name : "none";
            }
        }

        /// <summary>The voice in use as the player hears it named (F12), in the mod's language.</summary>
        public static string SpokenBackendName
        {
            get
            {
                ISpeechBackend b = current;
                return b != null ? b.SpokenName : Loc.Get("speech_backend_none");
            }
        }

        /// <summary>Tests: whether a speech thread started by Start is still running.</summary>
        internal static bool SpeechThreadAlive
        {
            get
            {
                Thread t = worker;
                return t != null && t.IsAlive;
            }
        }

        private static int Ticks => TicksForTests != null ? TicksForTests() : Environment.TickCount;

        public static void Initialize(string pluginDir)
        {
            var n = new NvdaBackend();
            if (!n.Load(pluginDir)) LogWarn("NVDA controller client not loaded from " + pluginDir);
            Start(n, new HostBackend(pluginDir));
        }

        /// <summary>
        /// Starts the speech thread with these voices. It chooses one before it says the first line, so the first line
        /// already has a voice and the game does not wait for the helper to start.
        /// </summary>
        internal static void Start(ISpeechBackend nvdaBackend, ISpeechBackend hostBackend)
        {
            SetBackends(nvdaBackend, hostBackend);
            var t = new Thread(Run) { IsBackground = true, Name = "CWAccess speech" };
            lock (gate)
            {
                quit = false;
                worker = t;
            }
            t.Start();
        }

        /// <summary>
        /// Tests: speak with these voices (null for none), with no speech thread; DrainForTests does its work. The first
        /// choice is waiting, as at the start of the game.
        /// </summary>
        internal static void UseBackendsForTests(ISpeechBackend nvdaBackend, ISpeechBackend hostBackend)
        {
            SetBackends(nvdaBackend, hostBackend);
        }

        /// <summary>The voices to choose from; the first choice is asked for at once.</summary>
        private static void SetBackends(ISpeechBackend nvdaBackend, ISpeechBackend hostBackend)
        {
            nvda = nvdaBackend;
            host = hostBackend;
            nextCheck = Ticks + CheckMilliseconds;
            lock (gate)
            {
                choicesAsked++;
                Monitor.Pulse(gate);
            }
        }

        /// <summary>
        /// Tests: does on the calling thread everything the speech thread would do now: a voice choice asked for, every
        /// waiting line, and the recheck when it is due.
        /// </summary>
        internal static void DrainForTests()
        {
            while (Step(Ticks))
            {
            }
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
                choicesAsked++;
                if (announce) announceBackend = true;
                Monitor.Pulse(gate);
            }
        }

        /// <summary>Tests: nothing said or waiting, no voices, no speech thread, no voice change asked for.</summary>
        internal static void ResetForTests()
        {
            Thread t;
            lock (gate)
            {
                quit = true;
                Monitor.PulseAll(gate);
                t = worker;
                worker = null;
            }
            if (t != null) t.Join(2000);
            History.Clear();
            lastSpoken = string.Empty;
            lastSpokenTime = 0f;
            lock (gate)
            {
                queue.Clear();
                choicesAsked = 0;
                choicesMade = 0;
                quit = false;
            }
            nvda = new NvdaBackend();
            host = null;
            current = null;
            nvdaRunning = false;
            chosen = false;
            nextCheck = 0;
            forceHost = false;
            announceBackend = false;
            TicksForTests = null;
            LoggedForTests = null;
        }

        /// <summary>Called every frame on the game thread: says which voice is in use after F12.</summary>
        public static void Tick(float now)
        {
            if (!announceBackend) return;
            lock (gate)
            {
                // Still choosing: wait for the speech thread.
                if (choicesAsked != choicesMade) return;
                announceBackend = false;
            }
            Say(Loc.Get("speech_using", SpokenBackendName));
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
            Lines++;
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
            Thread t;
            lock (gate)
            {
                quit = true;
                queue.Clear();
                Monitor.Pulse(gate);
                t = worker;
            }
            try
            {
                // The thread is a background one: if it is stuck in a screen reader call, the game closes anyway.
                if (t != null && !t.Join(ShutdownMilliseconds)) LogWarn("Speech thread still busy at shutdown");
            }
            catch (Exception)
            {
                // Shutting down.
            }
            ISpeechBackend h = host;
            if (h != null) h.Dispose();
        }

        /// <summary>The speech thread: says what is queued, and every few seconds checks whether NVDA came or went.</summary>
        private static void Run()
        {
            Thread self = Thread.CurrentThread;
            while (true)
            {
                lock (gate)
                {
                    // A thread that is no longer the speech thread (tests reset it) ends as well.
                    while (!quit && worker == self && choicesAsked == choicesMade && queue.Count == 0)
                    {
                        int wait = nextCheck - Ticks;
                        if (wait <= 0) break;
                        Monitor.Wait(gate, wait);
                    }
                    if (quit || worker != self) return;
                }
                Step(Ticks);
            }
        }

        /// <summary>
        /// The speech thread's next piece of work, most urgent first: a voice choice asked for, the next line, the
        /// recheck when it is due (now and nextCheck are Ticks). False when there was nothing to do.
        /// </summary>
        private static bool Step(int now)
        {
            SpeechCommand command = default(SpeechCommand);
            int asked;
            bool choose;
            bool have;
            lock (gate)
            {
                if (quit) return false;
                asked = choicesAsked;
                choose = asked != choicesMade;
                have = !choose && queue.TryTake(out command);
            }
            if (!choose && !have && now - nextCheck < 0) return false;
            try
            {
                if (have)
                {
                    Perform(command);
                }
                else
                {
                    if (choose)
                    {
                        // The player asked (F12, the Speech output setting): voices that gave up are tried again.
                        ISpeechBackend n = nvda, h = host;
                        if (n != null) n.Retry();
                        if (h != null) h.Retry();
                    }
                    nextCheck = now + CheckMilliseconds;
                    Choose();
                }
            }
            catch (Exception e)
            {
                LogError("Speech thread: " + e.Message);
            }
            finally
            {
                if (choose)
                {
                    lock (gate) choicesMade = asked;
                }
            }
            return true;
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
            if (!b.Speak(command.Text, command.Cancel))
            {
                // The voice went away (NVDA closed, the helper ended): find another and say the line there.
                Choose();
                b = current;
                if (b == null || !b.Speak(command.Text, command.Cancel)) return;
            }
            // The helper speaks while NVDA runs: NVDA's braille display still shows the line (the Braille setting).
            ISpeechBackend n = nvda;
            if (n != null && b != n && nvdaRunning) n.Braille(command.Text);
        }

        /// <summary>The SAPI/JAWS helper speaks even while NVDA runs (the Speech output setting, or the "speech host" command).</summary>
        private static bool PreferHost => forceHost || Settings.SpeechOutput.Value == "helper";

        /// <summary>
        /// Picks the voice: the helper when it is wanted and can speak, else NVDA when it runs, else the helper. Made at
        /// the start, when asked, every few seconds, and when a line could not be said; only a change is logged.
        /// </summary>
        private static void Choose()
        {
            ISpeechBackend n = nvda, h = host;
            // NVDA is asked every time (its braille display shows the helper's lines too); the helper only when it is
            // wanted or NVDA is not there, so it is not started for nothing.
            bool nvdaUp = n != null && n.IsAvailable();
            ISpeechBackend next = null;
            if ((PreferHost || !nvdaUp) && h != null && h.IsAvailable()) next = h;
            else if (nvdaUp) next = n;
            nvdaRunning = nvdaUp;
            bool changed = !chosen || next != current;
            current = next;
            chosen = true;
            if (changed) LogInfo("Speech backend: " + BackendName);
        }

        internal static void LogInfo(string message)
        {
            Log.Info(message);
            Action<string> seen = LoggedForTests;
            if (seen != null) seen(message);
        }

        internal static void LogWarn(string message)
        {
            Log.Warn(message);
            Action<string> seen = LoggedForTests;
            if (seen != null) seen(message);
        }

        private static void LogError(string message)
        {
            Log.Error(message);
            Action<string> seen = LoggedForTests;
            if (seen != null) seen(message);
        }
    }
}
