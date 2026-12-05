using System;
using System.Collections.Generic;
using System.IO;
using CWAccess.Speech;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// Speech and braille through NVDA: an interrupt cuts NVDA off first, the braille display shows each line unless
    /// the Braille setting is off, and a closed NVDA (or a missing controller client) is noticed instead of crashing.
    /// </summary>
    public class NvdaBackendTests : ModTest
    {
        /// <summary>NVDA's controller client: notes each call; 0 is success, as in the real one.</summary>
        private sealed class ClientStub : INvdaClient
        {
            public readonly List<string> Calls = new List<string>();
            public int Running;
            public int SpeakResult;
            public bool Missing;

            private void Check()
            {
                if (Missing) throw new DllNotFoundException("nvdaControllerClient32.dll");
            }

            public int TestIfRunning()
            {
                Check();
                Calls.Add("test");
                return Running;
            }

            public int SpeakText(string text)
            {
                Check();
                Calls.Add("speak " + text);
                return SpeakResult;
            }

            public int CancelSpeech()
            {
                Check();
                Calls.Add("cancel");
                return 0;
            }

            public int BrailleMessage(string text)
            {
                Check();
                Calls.Add("braille " + text);
                return 0;
            }
        }

        /// <summary>The error NVDA's client returns when NVDA is not running (RPC server unavailable).</summary>
        private const int NotRunning = 1722;

        private readonly ClientStub client = new ClientStub();

        [Fact]
        public void EachLineIsSpokenAndShownInBraille()
        {
            var nvda = new NvdaBackend(client);
            Assert.True(nvda.Speak("Hello", false));
            Assert.Equal(new[] { "speak Hello", "braille Hello" }, client.Calls);
        }

        [Fact]
        public void AnInterruptCutsNvdaOffFirst()
        {
            var nvda = new NvdaBackend(client);
            nvda.Speak("Gun tab", true);
            Assert.Equal(new[] { "cancel", "speak Gun tab", "braille Gun tab" }, client.Calls);
            client.Calls.Clear();
            nvda.Stop();
            Assert.Equal(new[] { "cancel" }, client.Calls);
        }

        [Fact]
        public void WithTheBrailleSettingOffNothingIsSentToTheDisplay()
        {
            Settings.Braille.Value = false;
            var nvda = new NvdaBackend(client);
            Assert.True(nvda.Speak("Hello", true));
            Assert.False(nvda.Braille("Hello"));
            Assert.Equal(new[] { "cancel", "speak Hello" }, client.Calls);
        }

        [Fact]
        public void ALineNvdaDidNotTakeIsNotShownInBrailleEither()
        {
            // NVDA closed: the line is said by another voice (and shown then, if NVDA comes back).
            client.SpeakResult = NotRunning;
            var nvda = new NvdaBackend(client);
            Assert.False(nvda.Speak("Zombie", false));
            Assert.Equal(new[] { "speak Zombie" }, client.Calls);
        }

        [Fact]
        public void NvdaIsUsedOnlyWhileItRuns()
        {
            var nvda = new NvdaBackend(client);
            Assert.True(nvda.IsAvailable());
            client.Running = NotRunning;
            Assert.False(nvda.IsAvailable());
        }

        [Fact]
        public void AMissingControllerClientMeansNoNvdaAndNoCrash()
        {
            client.Missing = true;
            var nvda = new NvdaBackend(client);
            Assert.False(nvda.IsAvailable());
            Assert.False(nvda.Speak("Hello", true));
            Assert.False(nvda.Braille("Hello"));
            nvda.Stop();
        }

        [Fact]
        public void WithoutItsDllNvdaIsNeverAskedAndF12LooksForTheDllAgain()
        {
            string dir = TestPaths.NewTempDir();
            try
            {
                // The real client, never loaded: no call reaches the DLL.
                var nvda = new NvdaBackend();
                Assert.False(nvda.Load(dir));
                Assert.False(nvda.IsAvailable());
                Assert.False(nvda.Braille("Hello"));
                nvda.Retry();
                Assert.False(nvda.IsAvailable());
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void ItsNameIsNvdaInTheLogAndInSpeech()
        {
            var nvda = new NvdaBackend(client);
            Assert.Equal("NVDA", nvda.Name);
            Assert.Equal(Loc.Get("speech_backend_nvda"), nvda.SpokenName);
        }

        [Fact]
        public void WhileTheHelperSpeaksTheBrailleDisplayStillShowsTheLinesUnlessSwitchedOff()
        {
            var helper = new SpeakingHelper();
            Settings.SpeechOutput.Value = "helper";
            Speaker.UseBackendsForTests(new NvdaBackend(client), helper);
            Speaker.DrainForTests();
            client.Calls.Clear();
            Speaker.Queue("Zombie");
            Speaker.DrainForTests();
            Assert.Equal(new[] { "Q Zombie" }, helper.Said);
            Assert.Equal(new[] { "braille Zombie" }, client.Calls);
            Settings.Braille.Value = false;
            client.Calls.Clear();
            Speaker.Queue("Mutant");
            Speaker.DrainForTests();
            Assert.Empty(client.Calls);
        }

        /// <summary>A helper voice that always speaks.</summary>
        private sealed class SpeakingHelper : ISpeechBackend
        {
            public readonly List<string> Said = new List<string>();

            public string Name => "helper";

            public string SpokenName => "helper";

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
                Said.Add("stop");
            }

            public bool Braille(string text)
            {
                return false;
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
