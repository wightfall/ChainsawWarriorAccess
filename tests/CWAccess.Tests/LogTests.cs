using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// CWAccess\CWAccess.log, where the developer (and a player reporting a problem) finds what the mod did: every line
    /// arrives whole from any thread, the LogSpeech setting is kept, and starting or closing the log never fails.
    /// </summary>
    public class LogTests : IDisposable
    {
        private static readonly Regex LogLine = new Regex(@"^\d\d:\d\d:\d\d\.\d\d\d \[(Info|Warn|Error|say)\] ");
        private readonly string dir = TestPaths.NewTempDir();

        public LogTests()
        {
            Log.ResetForTests();
        }

        public void Dispose()
        {
            Log.ResetForTests();
            Directory.Delete(dir, true);
        }

        /// <summary>The lines of a log file, read while the mod may still be writing it.</summary>
        internal static string[] ReadLines(string file)
        {
            using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var r = new StreamReader(s, Encoding.UTF8))
            {
                return r.ReadToEnd().Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            }
        }

        /// <summary>The speech thread and the game thread log at the same time: no line is lost or cut into another.</summary>
        [Fact]
        public void LinesFromSeveralThreadsAtOnceAreNeitherLostNorBroken()
        {
            Log.Init(dir);
            const int threads = 8, lines = 400;
            var start = new ManualResetEvent(false);
            var workers = Enumerable.Range(0, threads).Select(t => new Thread(() =>
            {
                start.WaitOne();
                for (int i = 0; i < lines; i++)
                {
                    if (i % 2 == 0) Log.Info("thread " + t + " line " + i + " " + new string('x', 50));
                    else Log.Speech("thread " + t + " line " + i + " " + new string('y', 50));
                }
            })).ToList();
            workers.ForEach(w => w.Start());
            start.Set();
            workers.ForEach(w => w.Join());
            Log.Close();

            string[] all = ReadLines(Path.Combine(dir, "CWAccess.log"));
            Assert.Equal(threads * lines, all.Length);
            Assert.All(all, l => Assert.Matches(LogLine, l));
            for (int t = 0; t < threads; t++)
            {
                // Each thread's lines, whole and in the order it wrote them.
                var mine = all.Select(l => Regex.Match(l, @"thread (\d+) line (\d+) (x{50}|y{50})$")).Where(m => m.Success && m.Groups[1].Value == t.ToString())
                    .Select(m => int.Parse(m.Groups[2].Value)).ToList();
                Assert.Equal(Enumerable.Range(0, lines), mine);
            }
        }

        /// <summary>With LogSpeech off (F2) the log keeps the mod's own lines but none of the speech.</summary>
        [Fact]
        public void WithLogSpeechOffNoSpeechLinesAreWritten()
        {
            Log.Init(dir);
            Log.Speech("said before");
            Log.LogSpeech = false;
            Log.Speech("said after");
            Log.Warn("still logged");
            Log.Close();
            string[] all = ReadLines(Log.Path);
            Assert.Equal(2, all.Length);
            Assert.EndsWith("[say] said before", all[0]);
            Assert.EndsWith("[Warn] still logged", all[1]);
        }

        /// <summary>The game is closing: lines that come after the log is closed are dropped quietly.</summary>
        [Fact]
        public void AfterCloseNothingIsWrittenAndNothingThrows()
        {
            Log.Init(dir);
            Log.Info("before");
            Log.Close();
            Log.Info("after");
            Log.Error("after");
            Log.Speech("after");
            Log.Close();
            Assert.Single(ReadLines(Path.Combine(dir, "CWAccess.log")));
            // The file is no longer held open: it can be deleted.
            File.Delete(Path.Combine(dir, "CWAccess.log"));
        }

        /// <summary>A second start in the same folder keeps the open log (nothing logged so far is lost).</summary>
        [Fact]
        public void CallingInitTwiceIsSafe()
        {
            Log.Init(dir);
            Log.Info("one");
            Log.Init(dir);
            Log.Info("two");
            Log.Close();
            string[] all = ReadLines(Path.Combine(dir, "CWAccess.log"));
            Assert.Equal(2, all.Length);
            Assert.EndsWith("[Info] one", all[0]);
            Assert.EndsWith("[Info] two", all[1]);
        }

        /// <summary>A start in another folder closes the first log and writes on in the new one.</summary>
        [Fact]
        public void InitInAnotherFolderMovesTheLogThere()
        {
            string other = Path.Combine(dir, "other");
            Directory.CreateDirectory(other);
            Log.Init(dir);
            Log.Info("first");
            Log.Init(other);
            Log.Info("second");
            Assert.Equal(Path.Combine(other, "CWAccess.log"), Log.Path);
            // The first file is closed: it can be deleted while the second is open.
            Assert.Single(ReadLines(Path.Combine(dir, "CWAccess.log")));
            File.Delete(Path.Combine(dir, "CWAccess.log"));
            Assert.EndsWith("[Info] second", ReadLines(Log.Path).Single());
        }

        /// <summary>A new start writes a new file: the log of the last session is replaced.</summary>
        [Fact]
        public void EachStartBeginsANewFile()
        {
            File.WriteAllText(Path.Combine(dir, "CWAccess.log"), "old session\n");
            Log.Init(dir);
            Log.Info("new session");
            Assert.EndsWith("[Info] new session", ReadLines(Log.Path).Single());
        }

        /// <summary>No folder given: the open log goes on; a folder that cannot be written: the old log is closed, none is open.</summary>
        [Fact]
        public void ABadFolderNeverLeavesAFileOpen()
        {
            Log.Init(dir);
            Log.Init(null);
            Log.Info("still here");
            Assert.EndsWith("[Info] still here", ReadLines(Path.Combine(dir, "CWAccess.log")).Single());

            Log.Init(Path.Combine(dir, "missing", "folder"));
            Assert.Null(Log.Path);
            Log.Info("nowhere");
            // The first log is closed, not left locked.
            File.Delete(Path.Combine(dir, "CWAccess.log"));
            Log.Init(dir);
            Log.Info("again");
            Assert.EndsWith("[Info] again", ReadLines(Log.Path).Single());
        }

        /// <summary>Without a usable folder the mod runs on without a log.</summary>
        [Fact]
        public void NoFolderMeansNoLogAndNoError()
        {
            Log.Init(null);
            Log.Init(Path.Combine(dir, "missing", "folder"));
            Log.Info("nowhere");
            Log.Close();
            Assert.False(File.Exists(Path.Combine(dir, "missing", "folder", "CWAccess.log")));
        }

        /// <summary>
        /// An error thrown every frame (the mod's Update) is written only the first few times, not 60 times a second;
        /// the log ends with how often it came back. Other lines go on being written in between.
        /// </summary>
        [Fact]
        public void AnErrorThatComesBackEveryFrameIsWrittenOnlyAFewTimes()
        {
            Log.Init(dir);
            for (int i = 0; i < 1000; i++)
            {
                Log.Error("Update: System.NullReferenceException at CWAccess.AccessController.Update ()");
                if (i == 500) Log.Info("still running");
            }
            Log.Error("Update: another error");
            Log.Close();

            string[] all = ReadLines(Path.Combine(dir, "CWAccess.log")).Select(l => l.Substring(13)).ToArray();
            Assert.Equal(Log.RepeatsWritten, all.Count(l => l == "[Error] Update: System.NullReferenceException at CWAccess.AccessController.Update ()"));
            Assert.Single(all, l => l.StartsWith("[Error] The line above keeps coming back", StringComparison.Ordinal));
            Assert.Contains("[Info] still running", all);
            Assert.Contains("[Error] Update: another error", all);
            Assert.Equal("[Error] Came back " + (1000 - Log.RepeatsWritten) + " more times, not written: Update: System.NullReferenceException at CWAccess.AccessController.Update ()", all.Last());
            Assert.Equal(Log.RepeatsWritten + 4, all.Length);
        }

        /// <summary>Spoken lines and Info lines are never counted away: the same text said twice is in the log twice.</summary>
        [Fact]
        public void RepeatedSpeechAndInfoLinesAreAllWritten()
        {
            Log.Init(dir);
            for (int i = 0; i < 10; i++)
            {
                Log.Speech("Top.");
                Log.Info("same info");
            }
            Log.Close();
            string[] all = ReadLines(Path.Combine(dir, "CWAccess.log"));
            Assert.Equal(20, all.Length);
        }

        /// <summary>A new log counts afresh: an error repeated in the last session is written again in the next.</summary>
        [Fact]
        public void ANewLogCountsRepeatsAfresh()
        {
            Log.Init(dir);
            for (int i = 0; i < 10; i++) Log.Warn("again");
            Log.Close();
            Assert.EndsWith("[Warn] Came back 7 more times, not written: again", ReadLines(Path.Combine(dir, "CWAccess.log")).Last());

            Log.Init(dir);
            Log.Warn("again");
            Log.Close();
            Assert.EndsWith("[Warn] again", ReadLines(Path.Combine(dir, "CWAccess.log")).Single());
        }

        /// <summary>A long error is counted under its full text, but the count names only its first line.</summary>
        [Fact]
        public void TheCountNamesOnlyTheFirstLineOfAnError()
        {
            Log.Init(dir);
            for (int i = 0; i < 5; i++) Log.Error("Update: boom\n  at First ()\n  at Second ()");
            Log.Close();
            Assert.EndsWith("[Error] Came back 2 more times, not written: Update: boom", ReadLines(Path.Combine(dir, "CWAccess.log")).Last());
        }

        /// <summary>
        /// Errors that differ every time (a number in the text) are not counted away, so the file has a limit: past it
        /// one line says the log is full and nothing more is written.
        /// </summary>
        [Fact]
        public void TheLogStopsGrowingAtItsLimit()
        {
            Log.MaxBytes = 4096;
            Log.Init(dir);
            for (int i = 0; i < 1000; i++) Log.Error("Update: error number " + i);
            Log.Info("after the limit");
            Log.Close();

            string file = Path.Combine(dir, "CWAccess.log");
            Assert.InRange(new FileInfo(file).Length, 3000, 4096 + 200);
            string[] all = ReadLines(file);
            Assert.All(all, l => Assert.Matches(LogLine, l));
            Assert.Contains("[Warn] The log is full (4 KB): nothing more is written until the game is started again.", all.Last());
            Assert.DoesNotContain(all, l => l.Contains("after the limit"));
        }

        /// <summary>The limit is per file: a new start writes again.</summary>
        [Fact]
        public void AFullLogIsEmptyAgainAtTheNextStart()
        {
            Log.MaxBytes = 1024;
            Log.Init(dir);
            for (int i = 0; i < 100; i++) Log.Info("line " + i);
            Log.Close();
            Log.Init(dir);
            Log.Info("new session");
            Assert.EndsWith("[Info] new session", ReadLines(Log.Path).Single());
        }
    }
}
