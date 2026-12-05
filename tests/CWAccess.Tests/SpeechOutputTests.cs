using System.Linq;
using CWAccess.Speech;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// What happens to a line before it reaches a voice: a text the game sets twice in a moment is said once, empty
    /// texts and colour codes are never said, and the history keeps the last 100 lines.
    /// </summary>
    public class SpeechOutputTests : ModTest
    {
        [Fact]
        public void TheSameLineQueuedWithinAThirdOfASecondIsSaidOnce()
        {
            Speaker.Queue("Zombie");
            Wait(0.29f);
            Speaker.Queue("Zombie");
            Assert.Equal(new[] { "Zombie" }, Spoken);
            Wait(0.01f);
            Speaker.Queue("Zombie");
            Assert.Equal(new[] { "Zombie", "Zombie" }, Spoken);
        }

        [Fact]
        public void TheRepeatIsMeasuredFromTheLastTimeTheLineWasSaid()
        {
            Speaker.Queue("Zombie");
            Wait(0.2f);
            Speaker.Queue("Zombie");
            Wait(0.2f);
            // 0.4 seconds after the first, but only 0.2 after the one dropped: the dropped one does not count.
            Speaker.Queue("Zombie");
            Assert.Equal(new[] { "Zombie", "Zombie" }, Spoken);
        }

        [Fact]
        public void APressedKeyIsAlwaysAnsweredEvenWithTheSameText()
        {
            // Say interrupts: pressing a key twice says its answer twice.
            Speaker.Say("Wounds 3 of 10");
            Speaker.Say("Wounds 3 of 10");
            Assert.Equal(2, Spoken.Count);
            // A line queued right after the same interrupting line is the game repeating itself.
            Speaker.Queue("Wounds 3 of 10");
            Assert.Equal(2, Spoken.Count);
        }

        [Fact]
        public void AnotherLineInBetweenLetsTheFirstBeSaidAgain()
        {
            Speaker.Queue("a");
            Speaker.Queue("b");
            Speaker.Queue("a");
            Assert.Equal(new[] { "a", "b", "a" }, Spoken);
        }

        [Fact]
        public void EmptyTextsAndBareColourCodesAreNotSaid()
        {
            Speaker.Say(string.Empty);
            Speaker.Say(null);
            Speaker.Queue("   ");
            Speaker.Queue("[ff0000][-]");
            Assert.Empty(Spoken);
        }

        [Fact]
        public void ColourCodesAndLineBreaksAreRemovedBeforeSpeaking()
        {
            Speaker.Say("[ff0000]Red[-]\nalert\\nnow");
            Assert.Equal("Red alert now", LastSpoken);
        }

        [Fact]
        public void TheHistoryKeepsTheLast100Lines()
        {
            for (int i = 0; i < Speaker.HistorySize + 5; i++) Speaker.Queue("line " + i);
            Assert.Equal(100, Speaker.HistorySize);
            Assert.Equal(Speaker.HistorySize, Speaker.History.Count);
            Assert.Equal("line 5", Speaker.History.First());
            Assert.Equal("line 104", Speaker.History.Last());
        }

        [Fact]
        public void LinesAreKeptInTheHistoryEvenWithoutAVoice()
        {
            // No voice at all (none found): what the mod said is still in the history.
            Speaker.UseBackendsForTests(null, null);
            Speaker.DrainForTests();
            Speaker.Queue("Mutant");
            Speaker.DrainForTests();
            Assert.Equal(new[] { "Mutant" }, Spoken);
        }
    }
}
