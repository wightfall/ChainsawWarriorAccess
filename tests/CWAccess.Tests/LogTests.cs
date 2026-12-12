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
    }
}
