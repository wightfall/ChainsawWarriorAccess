using Xunit;

namespace CWAccess.Tests
{
    /// <summary>Equipment gained and lost is counted per kind of card.</summary>
    public class ChangesTests
    {
        [Fact]
        public void ASecondCopyIsAGain()
        {
            Assert.Equal(new[] { "Laser Lance" }, Changes.Added(new[] { "Laser Lance", "Needle" }, new[] { "Laser Lance", "Needle", "Laser Lance" }));
        }

        [Fact]
        public void TheSameCardsAgainAreNoChange()
        {
            Assert.Empty(Changes.Added(new[] { "A", "B", "B" }, new[] { "B", "A", "B" }));
        }

        [Fact]
        public void LossesAreGainsTheOtherWayRound()
        {
            Assert.Equal(new[] { "B" }, Changes.Added(new[] { "A" }, new[] { "A", "B" }));
            Assert.Equal(new[] { "B", "B" }, Changes.Added(new[] { "A" }, new[] { "B", "A", "B" }));
            Assert.Empty(Changes.Added(new[] { "A", "B" }, new[] { "A" }));
        }

        /// <summary>The first look at the equipment, or a list the game has not made yet, counts as empty.</summary>
        [Fact]
        public void AMissingListIsEmpty()
        {
            Assert.Equal(new[] { "A", "A" }, Changes.Added(null, new[] { "A", "A" }));
            Assert.Empty(Changes.Added(new[] { "A" }, null));
            Assert.Empty(Changes.Added<string>(null, null));
        }

        /// <summary>An empty entry in the list (a card without data) is counted like the others instead of failing every frame.</summary>
        [Fact]
        public void EmptyEntriesAreCountedToo()
        {
            Assert.Empty(Changes.Added(new[] { "A", null }, new[] { null, "A" }));
            Assert.Equal(new string[] { null }, Changes.Added(new[] { "A", null }, new[] { null, "A", null }));
            Assert.Equal(new[] { "B" }, Changes.Added(new string[] { null, null }, new[] { "B", null }));
        }

        [Fact]
        public void TheOrderOfTheNewListIsKept()
        {
            Assert.Equal(new[] { 3, 1, 3 }, Changes.Added(new[] { 2, 1 }, new[] { 3, 2, 1, 1, 3 }));
        }
    }
}
