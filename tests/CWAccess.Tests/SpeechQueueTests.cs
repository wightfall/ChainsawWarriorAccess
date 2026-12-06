using System.Collections.Generic;
using CWAccess.Speech;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The lines waiting for the speech thread. Speech runs off the game thread so a busy screen reader cannot freeze
    /// the game (it did when Tab or Shift reached NVDA and the game at the same time).
    /// </summary>
    public class SpeechQueueTests
    {
        private static List<string> Drain(SpeechQueue q)
        {
            var all = new List<string>();
            while (q.TryTake(out SpeechCommand c)) all.Add(c.ToString());
            return all;
        }

        [Fact]
        public void QueuedLinesAreSaidInOrder()
        {
            var q = new SpeechQueue();
            q.Add("one", false);
            q.Add("two", false);
            Assert.Equal(new[] { "one", "two" }, Drain(q));
        }

        [Fact]
        public void AnInterruptThrowsAwayWhatWasStillWaiting()
        {
            var q = new SpeechQueue();
            q.Add("old message", false);
            q.Add("older item", false);
            q.Add("Gun tab", true);
            Assert.Equal(new[] { "cancel Gun tab" }, Drain(q));
        }

        [Fact]
        public void LinesQueuedAfterAnInterruptFollowIt()
        {
            var q = new SpeechQueue();
            q.Add("Gun tab", true);
            q.Add("dice", false);
            Assert.Equal(new[] { "cancel Gun tab", "dice" }, Drain(q));
        }

        [Fact]
        public void StopSilencesEverything()
        {
            var q = new SpeechQueue();
            q.Add("a", false);
            q.Add("b", true);
            q.Stop();
            Assert.Equal(new[] { "cancel " }, Drain(q));
        }

        [Fact]
        public void EmptyTextIsNotQueued()
        {
            var q = new SpeechQueue();
            q.Add(string.Empty, true);
            q.Add(null, false);
            Assert.Equal(0, q.Count);
        }

        [Fact]
        public void AFloodKeepsTheNewestLinesAndStillCancels()
        {
            var q = new SpeechQueue();
            q.Add("start", true);
            for (int i = 0; i < SpeechQueue.Limit + 10; i++) q.Add("line " + i, false);
            List<string> all = Drain(q);
            Assert.Equal(SpeechQueue.Limit, all.Count);
            Assert.Equal("line " + (SpeechQueue.Limit + 9), all[all.Count - 1]);
            // The interrupt that started the flood still cuts off older speech.
            Assert.StartsWith("cancel ", all[0]);
        }

        [Fact]
        public void HoldingAKeyDoesNotPileUpSpeech()
        {
            // Twenty fast Tab presses: only the last item is still waiting to be said.
            var q = new SpeechQueue();
            for (int i = 0; i < 20; i++) q.Add("item " + i, true);
            Assert.Equal(new[] { "cancel item 19" }, Drain(q));
        }
    }
}
