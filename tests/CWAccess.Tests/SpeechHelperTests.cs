using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using CWAccess.Speech;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The SAPI/JAWS helper as the mod sees it: the commands it gets, one per line whatever the text; a helper that
    /// found no voice is not used and the log says why; a helper that ends is started again, but not forever.
    /// </summary>
    public class SpeechHelperTests : ModTest
    {
        /// <summary>A helper process: notes the lines it gets; the test makes it report and end.</summary>
        private sealed class HelperStub : IHelperProcess
        {
            public readonly List<string> Lines = new List<string>();
            public Action<string> Report;
            public bool Exited;
            public int Code = -1;
            public bool Broken;
            public bool Ended;

            /// <summary>What it reports when it gets a line ("?"), or null for nothing.</summary>
            public Func<string, string> Answer;

            public void Send(string line)
            {
                if (Broken || Exited) throw new IOException("The pipe is being closed.");
                Lines.Add(line);
                string answer = Answer != null ? Answer(line) : null;
                if (answer != null) Report(answer);
            }

            public bool HasExited => Exited;

            public int ExitCode => Exited ? Code : -1;

            public void End()
            {
                Ended = true;
                Exited = true;
            }

            /// <summary>It crashed: its reports end.</summary>
            public void Crash(int code)
            {
                Exited = true;
                Code = code;
                Report(null);
            }
        }

        private readonly List<HelperStub> started = new List<HelperStub>();
        private readonly List<string> logged = new List<string>();

        /// <summary>What each new helper reports at once (null: nothing yet, as a slow one).</summary>
        private string firstReport = "voice sapi";

        /// <summary>New helpers end as soon as they start (exit code 3).</summary>
        private bool endAtOnce;

        public SpeechHelperTests()
        {
            Speaker.LoggedForTests = m => logged.Add(m);
        }

        private HostBackend Backend()
        {
            return new HostBackend(report =>
            {
                var p = new HelperStub { Report = report };
                started.Add(p);
                if (endAtOnce) p.Crash(3);
                else if (firstReport != null) report(firstReport);
                return p;
            }) { StartWait = 0, QueryWait = 0 };
        }

        [Fact]
        public void SayInterruptsQueueWaitsAndStopIsX()
        {
            HostBackend helper = Backend();
            Assert.True(helper.Speak("Hello", true));
            Assert.True(helper.Speak("World", false));
            helper.Stop();
            Assert.Equal(new[] { "S Hello", "Q World", "X" }, started.Single().Lines);
        }

        [Fact]
        public void LineBreaksInATextDoNotSplitTheCommand()
        {
            HostBackend helper = Backend();
            string text = "One\nTwo\r\nThree\rFour" + (char)0x2028 + "Five" + (char)0x85 + "Six";
            helper.Speak(text, false);
            Assert.Equal(new[] { "Q One Two Three Four Five Six" }, started.Single().Lines);
        }

        [Fact]
        public void TheHelperStartsWhenFirstNeededAndOnlyOnce()
        {
            HostBackend helper = Backend();
            Assert.Empty(started);
            Assert.True(helper.IsAvailable());
            Assert.True(helper.IsAvailable());
            helper.Speak("Hello", true);
            Assert.Single(started);
            Assert.Equal("Speech helper: voice sapi", logged.Single());
        }

        [Fact]
        public void AHelperWithoutAVoiceIsNotUsedAndTheLogSaysWhy()
        {
            firstReport = "voice none: JAWS is not running; no Windows (SAPI) voice is installed";
            HostBackend helper = Backend();
            Assert.False(helper.IsAvailable());
            Assert.False(helper.Speak("Hello", true));
            Assert.Equal("none", helper.Voice);
            Assert.Contains("Speech helper: voice none: JAWS is not running; no Windows (SAPI) voice is installed", logged);
            // It is asked again (JAWS may start), but the same answer is logged only once.
            Assert.False(helper.IsAvailable());
            Assert.Equal(1, logged.Count(l => l.Contains("voice none")));
            Assert.Single(started);
        }

        [Fact]
        public void WhenJawsStartsTheHelperWithoutAVoiceIsUsedAgain()
        {
            firstReport = "voice none: JAWS is not running; no Windows (SAPI) voice is installed";
            HostBackend helper = Backend();
            Assert.False(helper.IsAvailable());
            started[0].Answer = line => line == "?" ? "voice jaws" : null;
            Assert.True(helper.IsAvailable());
            Assert.Equal("jaws", helper.Voice);
            Assert.Equal(Loc.Get("speech_backend_jaws"), helper.SpokenName);
            Assert.True(helper.Speak("Hello", true));
            Assert.Equal("S Hello", started[0].Lines.Last());
        }

        [Fact]
        public void AnAnswerThatComesAMomentLaterIsUsedAtOnce()
        {
            firstReport = "voice none: JAWS is not running; no Windows (SAPI) voice is installed";
            HostBackend helper = Backend();
            Assert.False(helper.IsAvailable());
            HelperStub stub = started[0];
            Thread answering = null;
            // JAWS has started: the helper answers the question on its own thread, a moment later.
            stub.Answer = line =>
            {
                if (line != "?") return null;
                answering = new Thread(() =>
                {
                    Thread.Sleep(50);
                    stub.Report("voice jaws");
                });
                answering.Start();
                return null;
            };
            helper.QueryWait = 5000;
            var clock = Stopwatch.StartNew();
            Assert.True(helper.IsAvailable());
            Assert.True(clock.ElapsedMilliseconds < 5000);
            answering.Join();
            Assert.Equal("jaws", helper.Voice);
        }

        [Fact]
        public void AHelperThatDoesNotAnswerHoldsTheChoiceUpOnlyBriefly()
        {
            firstReport = "voice none: JAWS is not running; no Windows (SAPI) voice is installed";
            HostBackend helper = Backend();
            helper.QueryWait = 100;
            var clock = Stopwatch.StartNew();
            Assert.False(helper.IsAvailable());
            Assert.True(clock.ElapsedMilliseconds < 2000, "took " + clock.ElapsedMilliseconds + " ms");
        }

        [Fact]
        public void TheHelperNamesTheVoiceItSpeaksWith()
        {
            firstReport = null;
            HostBackend helper = Backend();
            Assert.Equal(Loc.Get("speech_backend_helper"), helper.SpokenName);
            Assert.Equal("SAPI/JAWS helper", helper.Name);
            // A helper that has not reported yet is used: it speaks once it is ready.
            Assert.True(helper.IsAvailable());
            started[0].Report("voice sapi");
            Assert.Equal("the Windows voice", helper.SpokenName);
            started[0].Report("voice jaws");
            Assert.Equal("JAWS", helper.SpokenName);
        }

        [Fact]
        public void WhenTheHelperEndsTheNextLineStartsANewOne()
        {
            HostBackend helper = Backend();
            helper.Speak("one", false);
            started[0].Crash(-532462766);
            Assert.True(helper.Speak("two", false));
            Assert.Equal(2, started.Count);
            Assert.True(started[0].Ended);
            Assert.Equal(new[] { "Q two" }, started[1].Lines);
            Assert.Contains("Speech helper ended (exit code -532462766)", logged);
        }

        [Fact]
        public void AHelperWhoseInputIsClosedIsReplacedWithTheNextLine()
        {
            HostBackend helper = Backend();
            helper.Speak("one", false);
            started[0].Broken = true;
            // The line is lost to this helper: the mod says it with another voice.
            Assert.False(helper.Speak("two", false));
            Assert.True(helper.Speak("three", false));
            Assert.Equal(2, started.Count);
            Assert.Equal(new[] { "Q three" }, started[1].Lines);
        }

        [Fact]
        public void AHelperThatKeepsEndingIsLeftAloneUntilThePlayerAsks()
        {
            endAtOnce = true;
            HostBackend helper = Backend();
            for (int i = 0; i < HostBackend.MaxFailedStarts + 3; i++) Assert.False(helper.IsAvailable());
            Assert.Equal(HostBackend.MaxFailedStarts, started.Count);
            Assert.Single(logged.Where(l => l.Contains("not started again")));
            Assert.Contains("Speech helper ended (exit code 3)", logged);
            // F12 or the Speech output setting: tried again.
            endAtOnce = false;
            helper.Retry();
            Assert.True(helper.IsAvailable());
            Assert.Equal(HostBackend.MaxFailedStarts + 1, started.Count);
        }

        [Fact]
        public void AHelperThatSpokeAndLaterCrashedIsStartedAgainEachTime()
        {
            HostBackend helper = Backend();
            for (int i = 0; i < HostBackend.MaxFailedStarts + 2; i++)
            {
                Assert.True(helper.Speak("line " + i, false));
                started.Last().Crash(1);
            }
            Assert.Equal(HostBackend.MaxFailedStarts + 2, started.Count);
        }

        [Fact]
        public void TheLastWordsOfAnEndedHelperAreIgnored()
        {
            HostBackend helper = Backend();
            helper.IsAvailable();
            HelperStub old = started[0];
            old.Crash(1);
            helper.IsAvailable();
            old.Report("voice none: JAWS is not running");
            Assert.Equal("sapi", helper.Voice);
            Assert.True(helper.IsAvailable());
        }

        [Fact]
        public void ErrorsOfTheHelperAreLoggedOnce()
        {
            HostBackend helper = Backend();
            helper.IsAvailable();
            started[0].Report("error Access is denied.");
            started[0].Report("error Access is denied.");
            Assert.Single(logged.Where(l => l == "Speech helper: error Access is denied."));
        }

        [Fact]
        public void DisposeEndsTheHelperAndStartsNoOther()
        {
            HostBackend helper = Backend();
            helper.IsAvailable();
            helper.Dispose();
            Assert.True(started[0].Ended);
            Assert.False(helper.IsAvailable());
            Assert.False(helper.Speak("Hello", true));
            Assert.Single(started);
        }

        [Fact]
        public void AMissingHelperProgramIsLoggedAndNotUsed()
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                var helper = new HostBackend(dir);
                Assert.False(helper.IsAvailable());
                Assert.False(helper.Speak("Hello", true));
                Assert.Contains(logged, l => l.StartsWith("Speech helper could not start") && l.Contains(HostBackend.ExeName));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void WithTheHelperChosenButSilentNvdaSpeaksAndTheHelperIsUsedOnceJawsRuns()
        {
            firstReport = "voice none: JAWS is not running; no Windows (SAPI) voice is installed";
            var nvda = new RunningNvda();
            Settings.SpeechOutput.Value = "helper";
            int ticks = 0;
            Speaker.TicksForTests = () => ticks;
            Speaker.UseBackendsForTests(nvda, Backend());
            Speaker.DrainForTests();
            Assert.Equal("NVDA", Speaker.BackendName);
            Assert.Contains(logged, l => l.Contains("no Windows (SAPI) voice is installed"));
            Speaker.Queue("Zombie");
            Speaker.DrainForTests();
            Assert.Equal(new[] { "Q Zombie" }, nvda.Said);
            // JAWS starts: the helper answers the recheck's question with its new voice.
            started[0].Answer = line => line == "?" ? "voice jaws" : null;
            ticks += Speaker.CheckMilliseconds;
            Speaker.DrainForTests();
            Assert.Equal("SAPI/JAWS helper", Speaker.BackendName);
            Speaker.Detect(announce: true);
            Speaker.DrainForTests();
            Speaker.Tick(Now);
            Assert.Equal("Speech through JAWS.", LastSpoken);
        }

        [Fact]
        public void TheHelpersVoiceIsNamedInThai()
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                Directory.CreateDirectory(Path.Combine(dir, "Languages"));
                File.Copy(TestPaths.Thai, Path.Combine(dir, "Languages", "th.txt"));
                Loc.Init(dir, "th");
                firstReport = null;
                HostBackend helper = Backend();
                Assert.Equal("JAWS หรือเสียงของ Windows", helper.SpokenName);
                helper.IsAvailable();
                started[0].Report("voice sapi");
                Assert.Equal("เสียงของ Windows", helper.SpokenName);
                Speaker.UseBackendsForTests(null, helper);
                Speaker.Detect(announce: true);
                Speaker.DrainForTests();
                Speaker.Tick(Now);
                Assert.Equal("พูดผ่าน เสียงของ Windows", LastSpoken);
            }
            finally
            {
                Loc.Use("en");
                Directory.Delete(dir, true);
            }
        }

        /// <summary>NVDA, running.</summary>
        private sealed class RunningNvda : ISpeechBackend
        {
            public readonly List<string> Said = new List<string>();

            public string Name => "NVDA";

            public string SpokenName => "NVDA";

            public bool IsAvailable()
            {
                return true;
            }

            public bool Speak(string text, bool interrupt)
            {
                Said.Add((interrupt ? "S " : "Q ") + text);
                return true;
            }

            public void Stop()
            {
            }

            public bool Braille(string text)
            {
                return true;
            }

            public void Retry()
            {
            }

            public void Dispose()
            {
            }
        }
    }
}
