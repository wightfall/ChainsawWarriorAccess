using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using CWAccess.Speech;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The speech thread and the choice of voice: lines reach the voice in order, an interrupt or Control drops what
    /// was still waiting, a voice that goes away is replaced at once, NVDA starting or closing is noticed, F12 and the
    /// Speech output setting say which voice speaks, and the game never waits for any of it.
    /// </summary>
    public class SpeechThreadTests : ModTest
    {
        /// <summary>A voice that notes what it is asked to do; safe to use from the speech thread.</summary>
        private sealed class Voice : ISpeechBackend
        {
            private readonly object gate = new object();
            private readonly List<string> said = new List<string>();
            private readonly List<string> brailled = new List<string>();

            public Voice(string name)
            {
                Name = name;
            }

            public bool Up = true;
            public bool Fails;
            public int Asked;
            public int Retries;
            public bool Disposed;

            /// <summary>When set, Speak waits for it (a screen reader stuck in a call); Entered is set meanwhile.</summary>
            public ManualResetEvent Hold;
            public readonly ManualResetEvent Entered = new ManualResetEvent(false);

            public string Name { get; }

            public string SpokenName => "the " + Name + " voice";

            public List<string> Said
            {
                get
                {
                    lock (gate) return new List<string>(said);
                }
            }

            public List<string> Brailled
            {
                get
                {
                    lock (gate) return new List<string>(brailled);
                }
            }

            /// <summary>Runs while the voice is being asked (something happens in the middle of a choice).</summary>
            public Action WhileAsked;

            public bool IsAvailable()
            {
                Asked++;
                bool up = Up;
                if (WhileAsked != null) WhileAsked();
                return up;
            }

            public bool Speak(string text, bool interrupt)
            {
                Entered.Set();
                if (Hold != null) Hold.WaitOne();
                if (Fails) return false;
                lock (gate) said.Add((interrupt ? "S " : "Q ") + text);
                return true;
            }

            public void Stop()
            {
                lock (gate) said.Add("stop");
            }

            public bool Braille(string text)
            {
                lock (gate) brailled.Add(text);
                return true;
            }

            public void Retry()
            {
                Retries++;
            }

            public void Dispose()
            {
                Disposed = true;
            }
        }

        private readonly Voice nvda = new Voice("NVDA");
        private readonly Voice helper = new Voice("helper");
        private readonly List<string> logged = new List<string>();
        private int ticks = 1000000;

        public SpeechThreadTests()
        {
            Speaker.TicksForTests = () => ticks;
            Speaker.LoggedForTests = m =>
            {
                lock (logged) logged.Add(m);
            };
        }

        private List<string> Logged
        {
            get
            {
                lock (logged) return new List<string>(logged);
            }
        }

        /// <summary>The voices of the game; the first choice is made, as when the game starts.</summary>
        private void Begin(ISpeechBackend n, ISpeechBackend h)
        {
            Speaker.UseBackendsForTests(n, h);
            Speaker.DrainForTests();
        }

        /// <summary>Milliseconds pass on the speech thread's clock, then it does what is due.</summary>
        private void Pass(int milliseconds)
        {
            ticks += milliseconds;
            Speaker.DrainForTests();
        }

        private static void WaitFor(Func<bool> done)
        {
            var clock = Stopwatch.StartNew();
            while (!done())
            {
                Assert.True(clock.ElapsedMilliseconds < 5000, "timed out");
                Thread.Sleep(5);
            }
        }

        [Fact]
        public void LinesAreSaidInTheOrderTheyCame()
        {
            Begin(nvda, helper);
            Speaker.Say("one");
            Speaker.Queue("two");
            Speaker.Queue("three");
            Speaker.DrainForTests();
            Assert.Equal(new[] { "S one", "Q two", "Q three" }, nvda.Said);
            Assert.Empty(helper.Said);
        }

        [Fact]
        public void AnInterruptDropsTheLinesStillWaiting()
        {
            Begin(nvda, helper);
            Speaker.Queue("old message");
            Speaker.Queue("old item");
            Speaker.Say("Gun tab");
            Speaker.DrainForTests();
            Assert.Equal(new[] { "S Gun tab" }, nvda.Said);
        }

        [Fact]
        public void ControlStopsTheVoiceAndDropsWhatWasWaiting()
        {
            Begin(nvda, helper);
            Speaker.Queue("a long card text");
            Speaker.Queue("the next line");
            Speaker.Stop();
            Speaker.DrainForTests();
            Assert.Equal(new[] { "stop" }, nvda.Said);
        }

        [Fact]
        public void WhenNvdaClosesTheLineIsSaidAgainByTheHelper()
        {
            Begin(nvda, helper);
            Assert.Equal("NVDA", Speaker.BackendName);
            nvda.Up = false;
            nvda.Fails = true;
            Speaker.Queue("Zombie");
            Speaker.DrainForTests();
            Assert.Equal(new[] { "Q Zombie" }, helper.Said);
            Assert.Equal("helper", Speaker.BackendName);
            Assert.Equal("Speech backend: helper", Logged.Last());
        }

        [Fact]
        public void WithNoVoiceLeftTheLineIsDroppedAndTheVoiceIsNotAskedForEveryLine()
        {
            Begin(nvda, helper);
            nvda.Up = helper.Up = false;
            nvda.Fails = true;
            Speaker.Queue("lost");
            Speaker.DrainForTests();
            Assert.Equal("none", Speaker.BackendName);
            int asked = nvda.Asked + helper.Asked;
            Speaker.Queue("also lost");
            Speaker.Queue("and this");
            Speaker.DrainForTests();
            Assert.Equal(asked, nvda.Asked + helper.Asked);
        }

        [Fact]
        public void TheRecheckEveryFiveSecondsSwitchesWhenNvdaStartsOrCloses()
        {
            nvda.Up = false;
            Begin(nvda, helper);
            Assert.Equal("helper", Speaker.BackendName);
            nvda.Up = true;
            Pass(Speaker.CheckMilliseconds - 1);
            Assert.Equal("helper", Speaker.BackendName);
            Pass(1);
            Assert.Equal("NVDA", Speaker.BackendName);
            nvda.Up = false;
            Pass(Speaker.CheckMilliseconds);
            Assert.Equal("helper", Speaker.BackendName);
            Assert.Equal(new[] { "Speech backend: helper", "Speech backend: NVDA", "Speech backend: helper" }, Logged);
        }

        [Fact]
        public void TheVoiceIsChosenAgainOnlyWhenAskedOrAtTheRecheckAndOnlyChangesAreLogged()
        {
            Begin(nvda, helper);
            int asked = nvda.Asked;
            for (int i = 0; i < 5; i++) Speaker.Queue("line " + i);
            Speaker.DrainForTests();
            Assert.Equal(asked, nvda.Asked);
            Speaker.Detect();
            Speaker.DrainForTests();
            Assert.Equal(asked + 1, nvda.Asked);
            Pass(Speaker.CheckMilliseconds);
            Assert.Equal(asked + 2, nvda.Asked);
            // NVDA all along: the first choice is the only line in the log.
            Assert.Equal(new[] { "Speech backend: NVDA" }, Logged);
            // The helper is not even asked (nor started) while NVDA speaks.
            Assert.Equal(0, helper.Asked);
        }

        [Fact]
        public void TheGameDoesNotWaitForTheFirstChoice()
        {
            Speaker.UseBackendsForTests(nvda, helper);
            Speaker.Queue("Chainsaw Warrior Access loaded");
            // Nothing has been asked yet: the speech thread chooses before it says the first line.
            Assert.Equal(0, nvda.Asked);
            Speaker.DrainForTests();
            Assert.Equal(new[] { "Q Chainsaw Warrior Access loaded" }, nvda.Said);
        }

        [Fact]
        public void F12SaysTheVoiceOnlyAfterItIsChosen()
        {
            nvda.Up = false;
            Begin(nvda, helper);
            nvda.Up = true;
            TakeSpeech();
            Speaker.Detect(announce: true);
            Speaker.Tick(Now);
            // Still choosing: nothing is said yet, and certainly not the old voice.
            Assert.Empty(Spoken);
            Speaker.DrainForTests();
            Speaker.Tick(Now);
            Assert.Equal(new[] { Loc.Get("speech_using", "the NVDA voice") }, Spoken);
            // Said once.
            Speaker.Tick(Now);
            Assert.Single(Spoken);
            // The start and F12 both try again a voice that had given up.
            Assert.Equal(2, helper.Retries);
            Assert.Equal(2, nvda.Retries);
        }

        [Fact]
        public void ARequestMadeWhileChoosingIsNotLost()
        {
            Begin(nvda, helper);
            bool again = false;
            nvda.WhileAsked = () =>
            {
                if (again) return;
                again = true;
                // NVDA closes and F12 is pressed again while the speech thread is still choosing.
                nvda.Up = false;
                Speaker.Detect(announce: true);
            };
            Speaker.Detect(announce: true);
            Speaker.DrainForTests();
            Speaker.Tick(Now);
            Assert.Equal("helper", Speaker.BackendName);
            Assert.Equal(Loc.Get("speech_using", "the helper voice"), LastSpoken);
        }

        [Fact]
        public void ForceHostUsesTheHelperAndAutoGoesBackToNvda()
        {
            Begin(nvda, helper);
            Speaker.Force("host");
            Speaker.DrainForTests();
            Assert.Equal("helper", Speaker.BackendName);
            Speaker.Tick(Now);
            Assert.Equal(Loc.Get("speech_using", "the helper voice"), LastSpoken);
            Speaker.Force("auto");
            Speaker.DrainForTests();
            Assert.Equal("NVDA", Speaker.BackendName);
            Speaker.Tick(Now);
            Assert.Equal(Loc.Get("speech_using", "the NVDA voice"), LastSpoken);
        }

        [Fact]
        public void TheHelperSettingUsesTheHelperEvenWhileNvdaRuns()
        {
            Begin(nvda, helper);
            Settings.SpeechOutput.Value = "helper";
            Speaker.Detect(announce: true);
            Speaker.DrainForTests();
            Assert.Equal("helper", Speaker.BackendName);
            Speaker.Queue("Mutant");
            Speaker.DrainForTests();
            Assert.Equal(new[] { "Q Mutant" }, helper.Said);
            Assert.Empty(nvda.Said);
        }

        [Fact]
        public void WhenTheChosenHelperFailsNvdaSpeaks()
        {
            Settings.SpeechOutput.Value = "helper";
            Begin(nvda, helper);
            Assert.Equal("helper", Speaker.BackendName);
            // The helper cannot speak any more: the line is said by NVDA.
            helper.Up = false;
            helper.Fails = true;
            Speaker.Queue("Rat pack");
            Speaker.DrainForTests();
            Assert.Equal(new[] { "Q Rat pack" }, nvda.Said);
            Assert.Equal("NVDA", Speaker.BackendName);
            // The helper is back: the recheck returns to it, as the setting asks.
            helper.Up = true;
            helper.Fails = false;
            Pass(Speaker.CheckMilliseconds);
            Assert.Equal("helper", Speaker.BackendName);
        }

        [Fact]
        public void TheHelperSettingWithoutAHelperFallsBackToNvdaAtOnce()
        {
            helper.Up = false;
            Settings.SpeechOutput.Value = "helper";
            Begin(nvda, helper);
            Assert.Equal("NVDA", Speaker.BackendName);
        }

        [Fact]
        public void SettingSpeechOutputBackToAutomaticReturnsToNvda()
        {
            Settings.SpeechOutput.Value = "helper";
            Begin(nvda, helper);
            Settings.SpeechOutput.Value = "auto";
            Speaker.Detect(announce: true);
            Speaker.DrainForTests();
            Assert.Equal("NVDA", Speaker.BackendName);
            Speaker.Queue("Dice: 6.");
            Speaker.DrainForTests();
            Assert.Equal(new[] { "Q Dice: 6." }, nvda.Said);
        }

        [Fact]
        public void WhileTheHelperSpeaksNvdasBrailleDisplayShowsTheLines()
        {
            Settings.SpeechOutput.Value = "helper";
            Begin(nvda, helper);
            Speaker.Queue("Zombie");
            Speaker.Stop();
            Speaker.Queue("Wounds 3 of 10");
            Speaker.DrainForTests();
            Assert.Equal(new[] { "stop", "Q Wounds 3 of 10" }, helper.Said);
            Assert.Equal(new[] { "Wounds 3 of 10" }, nvda.Brailled);
            Assert.Empty(nvda.Said);
        }

        [Fact]
        public void WithoutNvdaTheHelpersLinesAreNotSentToBraille()
        {
            nvda.Up = false;
            Begin(nvda, helper);
            Speaker.Queue("Zombie");
            Speaker.DrainForTests();
            Assert.Equal(new[] { "Q Zombie" }, helper.Said);
            Assert.Empty(nvda.Brailled);
        }

        [Fact]
        public void TheRealSpeechThreadSaysWhatTheGameQueues()
        {
            Speaker.TicksForTests = null;
            Speaker.Start(nvda, null);
            Speaker.Say("one");
            Speaker.Queue("two");
            WaitFor(() => nvda.Said.Count == 2);
            Assert.Equal(new[] { "S one", "Q two" }, nvda.Said);
            Speaker.Shutdown();
            Assert.False(Speaker.SpeechThreadAlive);
        }

        [Fact]
        public void ShutdownStopsTheSpeechThreadWithinItsTimeout()
        {
            Speaker.TicksForTests = null;
            Speaker.Start(nvda, helper);
            Speaker.Queue("bye");
            WaitFor(() => nvda.Said.Count == 1);
            var clock = Stopwatch.StartNew();
            Speaker.Shutdown();
            Assert.True(clock.ElapsedMilliseconds < Speaker.ShutdownMilliseconds, "took " + clock.ElapsedMilliseconds + " ms");
            Assert.False(Speaker.SpeechThreadAlive);
            Assert.True(helper.Disposed);
        }

        [Fact]
        public void AStuckScreenReaderDoesNotKeepTheGameFromClosing()
        {
            Speaker.TicksForTests = null;
            nvda.Hold = new ManualResetEvent(false);
            try
            {
                Speaker.Start(nvda, helper);
                Speaker.Queue("NVDA is busy");
                Assert.True(nvda.Entered.WaitOne(5000));
                var clock = Stopwatch.StartNew();
                Speaker.Shutdown();
                Assert.True(clock.ElapsedMilliseconds < Speaker.ShutdownMilliseconds + 1000, "took " + clock.ElapsedMilliseconds + " ms");
                // It waited for the thread, then gave up on it; the helper was closed all the same.
                Assert.True(clock.ElapsedMilliseconds >= Speaker.ShutdownMilliseconds - 50);
                Assert.True(Speaker.SpeechThreadAlive);
                Assert.True(helper.Disposed);
            }
            finally
            {
                nvda.Hold.Set();
            }
            WaitFor(() => !Speaker.SpeechThreadAlive);
            // The line it was stuck on is not followed by anything after the shutdown.
            Assert.True(nvda.Said.Count <= 1);
        }

        [Fact]
        public void TheSpeechThreadNeverReadsTheGameClock()
        {
            Speaker.TicksForTests = null;
            int gameThread = Thread.CurrentThread.ManagedThreadId;
            int otherThreads = 0;
            Clock.Override = () =>
            {
                if (Thread.CurrentThread.ManagedThreadId != gameThread) Interlocked.Increment(ref otherThreads);
                return Now;
            };
            Speaker.Start(nvda, helper);
            Speaker.Say("one");
            Speaker.Detect(announce: true);
            Speaker.Queue("two");
            Speaker.Stop();
            Speaker.Queue("three");
            WaitFor(() => nvda.Said.Contains("Q three"));
            Speaker.Shutdown();
            Assert.Equal(0, otherThreads);
        }

        [Fact]
        public void ResettingForTestsEndsTheSpeechThreadAndForgetsTheVoices()
        {
            Speaker.TicksForTests = null;
            Speaker.Start(nvda, helper);
            WaitFor(() => Speaker.BackendName == "NVDA");
            Speaker.ResetForTests();
            Assert.False(Speaker.SpeechThreadAlive);
            Assert.Equal("none", Speaker.BackendName);
            Speaker.Queue("not said");
            Speaker.DrainForTests();
            Assert.Empty(nvda.Said);
        }

        [Fact]
        public void ThaiPlayersHearTheVoiceNamedInThai()
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                Directory.CreateDirectory(Path.Combine(dir, "Languages"));
                File.Copy(TestPaths.Thai, Path.Combine(dir, "Languages", "th.txt"));
                Loc.Init(dir, "th");
                nvda.Up = helper.Up = false;
                Begin(nvda, helper);
                Speaker.Detect(announce: true);
                Speaker.DrainForTests();
                Speaker.Tick(Now);
                Assert.Equal("พูดผ่าน ไม่มี เพราะไม่พบเสียงพูดใดเลย", LastSpoken);
                // The log keeps the English names.
                Assert.Equal("Speech backend: none", Logged.Last());
            }
            finally
            {
                Loc.Use("en");
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void WithNoVoiceAtAllF12SaysSoInTheHistory()
        {
            nvda.Up = helper.Up = false;
            Begin(nvda, helper);
            Speaker.Detect(announce: true);
            Speaker.DrainForTests();
            Speaker.Tick(Now);
            Assert.Equal("Speech through nothing: no voice was found.", LastSpoken);
            Assert.Equal(Loc.Get("speech_backend_none"), Speaker.SpokenBackendName);
            Assert.Equal("none", Speaker.BackendName);
        }
    }
}
