using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CWAccess.SpeechHost;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// CWAccess.SpeechHost.exe, the helper that speaks through JAWS or the Windows voice: it understands the mod's
    /// lines, speaks with JAWS while it runs and SAPI otherwise, and tells the mod which voice it has, or why it has
    /// none, instead of staying silent.
    /// </summary>
    public class SpeechHostTests : ModTest
    {
        /// <summary>A voice of the helper: notes what it is asked to do.</summary>
        private sealed class VoiceStub : IHostVoice
        {
            public readonly List<string> Done = new List<string>();
            public bool IsReady = true;
            public string Problem;
            public bool Throws;

            public VoiceStub(string name, string problem)
            {
                Name = name;
                Problem = problem;
            }

            public string Name { get; }

            public bool Ready(out string problem)
            {
                problem = IsReady ? null : Problem;
                return IsReady;
            }

            public void Speak(string text, bool interrupt)
            {
                if (Throws) throw new InvalidOperationException("Speech failed\r\nat line 2");
                Done.Add((interrupt ? "S " : "Q ") + text);
            }

            public void Stop()
            {
                Done.Add("stop");
            }
        }

        private readonly VoiceStub jaws = new VoiceStub("jaws", "JAWS is not running") { IsReady = false };
        private readonly VoiceStub sapi = new VoiceStub("sapi", "no Windows (SAPI) voice is installed");
        private readonly StringWriter reports = new StringWriter();

        private string[] Reports => reports.ToString().Split(new[] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);

        private VoiceHost Host()
        {
            return new VoiceHost(reports, jaws, sapi);
        }

        [Theory]
        [InlineData("S Hello", "Speak", true, "Hello")]
        [InlineData("Q Hello there", "Speak", false, "Hello there")]
        [InlineData("S  two spaces", "Speak", true, " two spaces")]
        [InlineData("Q X", "Speak", false, "X")]
        [InlineData("S QUIT", "Speak", true, "QUIT")]
        [InlineData("S ", "Speak", true, "")]
        [InlineData("X", "Stop", false, null)]
        [InlineData("?", "Status", false, null)]
        [InlineData("QUIT", "Quit", false, null)]
        [InlineData(null, "Quit", false, null)]
        [InlineData("", "Ignore", false, null)]
        [InlineData("S", "Ignore", false, null)]
        [InlineData("SHello", "Ignore", false, null)]
        [InlineData("Z Hello", "Ignore", false, null)]
        [InlineData("x", "Ignore", false, null)]
        [InlineData("quit", "Ignore", false, null)]
        public void EachLineOfTheModIsUnderstood(string line, string kind, bool interrupt, string text)
        {
            HostCommand c = HostProtocol.Parse(line);
            Assert.Equal(kind, c.Kind.ToString());
            Assert.Equal(interrupt, c.Interrupt);
            Assert.Equal(text, c.Text);
        }

        [Fact]
        public void TheVoiceIsReportedBeforeTheFirstLine()
        {
            Host().Run(new StringReader(string.Empty));
            Assert.Equal(new[] { "voice sapi" }, Reports);
        }

        [Fact]
        public void SayInterruptsQueueWaitsAndXStops()
        {
            Host().Run(new StringReader("S Hello\nQ World\nX\n"));
            Assert.Equal(new[] { "S Hello", "Q World", "stop" }, sapi.Done);
        }

        [Fact]
        public void JawsSpeaksWhileItRuns()
        {
            jaws.IsReady = true;
            Host().Run(new StringReader("S Hello\n"));
            Assert.Equal(new[] { "S Hello" }, jaws.Done);
            Assert.Empty(sapi.Done);
            Assert.Equal(new[] { "voice jaws" }, Reports);
        }

        [Fact]
        public void WithNoVoiceTheHelperSaysWhyOnceAndDropsTheLines()
        {
            sapi.IsReady = false;
            Host().Run(new StringReader("S Hello\nQ there\nX\n"));
            Assert.Equal(new[] { "voice none: JAWS is not running; no Windows (SAPI) voice is installed" }, Reports);
            Assert.Empty(sapi.Done);
            Assert.Empty(jaws.Done);
        }

        [Fact]
        public void AskingAlwaysGetsAnAnswer()
        {
            sapi.IsReady = false;
            VoiceHost host = Host();
            host.Run(new StringReader("?\n"));
            Assert.Equal(2, Reports.Length);
            // JAWS was started: the next question is answered with it.
            jaws.IsReady = true;
            Assert.True(host.Handle("?"));
            Assert.Equal("voice jaws", Reports.Last());
        }

        [Fact]
        public void WhenJawsStartsItTakesOverAndTheWindowsVoiceStops()
        {
            VoiceHost host = Host();
            host.Run(new StringReader("S one\n"));
            jaws.IsReady = true;
            host.Handle("Q two");
            Assert.Equal(new[] { "S one", "stop" }, sapi.Done);
            Assert.Equal(new[] { "Q two" }, jaws.Done);
            Assert.Equal(new[] { "voice sapi", "voice jaws" }, Reports);
            // JAWS closed: back to the Windows voice.
            jaws.IsReady = false;
            host.Handle("Q three");
            Assert.Equal("Q three", sapi.Done.Last());
            Assert.Equal("voice sapi", Reports.Last());
        }

        [Fact]
        public void QuitEndsTheHelperAndLaterLinesAreNotSaid()
        {
            Host().Run(new StringReader("S one\nQUIT\nS two\n"));
            Assert.Equal(new[] { "S one" }, sapi.Done);
        }

        [Fact]
        public void AFailedLineIsReportedOnceOnOneLineAndLaterLinesAreStillSaid()
        {
            VoiceHost host = Host();
            sapi.Throws = true;
            Assert.True(host.Handle("S a"));
            Assert.True(host.Handle("S b"));
            sapi.Throws = false;
            Assert.True(host.Handle("S c"));
            Assert.Equal(new[] { "S c" }, sapi.Done);
            Assert.Equal(new[] { "voice sapi", "error Speech failed  at line 2" }, Reports);
        }

        [Fact]
        public void AnInterruptWithoutTextOnlyStops()
        {
            Host().Run(new StringReader("S \nQ \n"));
            Assert.Equal(new[] { "stop" }, sapi.Done);
        }

        [Fact]
        public void UnknownLinesAreSkipped()
        {
            Host().Run(new StringReader("hello\nZ text\n\nS fine\n"));
            Assert.Equal(new[] { "S fine" }, sapi.Done);
            Assert.Equal(new[] { "voice sapi" }, Reports);
        }
    }
}
