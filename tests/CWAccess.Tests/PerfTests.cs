using System;
using System.IO;
using System.Linq;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>The debug command "perf": the developer finds in the log how long the mod's work took each frame.</summary>
    public class PerfTests : IDisposable
    {
        private readonly string dir = TestPaths.NewTempDir();

        public PerfTests()
        {
            Log.ResetForTests();
            Perf.ResetForTests();
            Log.Init(dir);
        }

        public void Dispose()
        {
            Perf.ResetForTests();
            Log.ResetForTests();
            Directory.Delete(dir, true);
        }

        private string[] LogLines => LogTests.ReadLines(Log.Path);

        [Fact]
        public void MeasuresForTheGivenTimeThenWritesOneResult()
        {
            Assert.False(Perf.Measuring);
            Perf.Start(100f, 2.5f);
            Assert.True(Perf.Measuring);
            Assert.EndsWith("[Info] perf: measuring for 2.5 s", LogLines.Single());

            Perf.Frame(Perf.Now(), 101f);
            Perf.Frame(Perf.Now(), 102.4f);
            Assert.True(Perf.Measuring);
            Perf.Frame(Perf.Now(), 102.5f);
            Assert.False(Perf.Measuring);
            Assert.Matches(@"\[Info\] perf: 3 frames, mod work per frame \d+\.\d us on average, \d+ us at most, \d+ garbage collections, heap [+-]\d+ KB$", LogLines.Last());

            // Frames after the result change nothing.
            Perf.Frame(Perf.Now(), 103f);
            Assert.Equal(2, LogLines.Length);
        }

        [Fact]
        public void StartingAgainBeginsANewMeasurement()
        {
            Perf.Start(100f, 1f);
            Perf.Frame(Perf.Now(), 100.5f);
            Perf.Start(100.5f, 1f);
            Perf.Frame(Perf.Now(), 101f);
            Perf.Frame(Perf.Now(), 101.5f);
            Assert.Contains("perf: 2 frames,", LogLines.Last());
        }

        [Fact]
        public void TheTimeOfAFrameIsMeasuredFromItsStart()
        {
            Perf.Start(0f, 1f);
            long started = Perf.Now() - System.Diagnostics.Stopwatch.Frequency / 100;
            Perf.Frame(started, 1f);
            // A frame that took 10 ms: about 10000 us.
            string result = LogLines.Last();
            int at = int.Parse(System.Text.RegularExpressions.Regex.Match(result, @"(\d+) us at most").Groups[1].Value);
            Assert.InRange(at, 9000, 1000000);
        }
    }
}
