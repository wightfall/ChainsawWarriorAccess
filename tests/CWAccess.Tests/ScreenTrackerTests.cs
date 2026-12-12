using System.Collections.Generic;
using System.Reflection;
using CWAccess.Game;
using CWAccess.Nav;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// Which screen has the keyboard: the same screen always gets the same context (so it keeps its state), the
    /// remembered screens stay few, and an open list keeps the keyboard.
    /// </summary>
    public class ScreenTrackerTests : ModTest
    {
        private sealed class Blank : ScreenContext
        {
            private readonly string id;

            public Blank(string id)
            {
                this.id = id;
            }

            public override string Id => "test:" + id;

            public override string Title()
            {
                return id;
            }

            public override List<NavItem> Build()
            {
                return new List<NavItem>();
            }
        }

        /// <summary>Shows a screen object the game had shown before (CUIManager keeps it in a private field).</summary>
        private static void ShowAgain(CGameScreen screen)
        {
            typeof(CUIManager).GetField("mpCurrentScreen", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, screen);
        }

        [Fact]
        public void TheSameScreenGetsTheSameContext()
        {
            FakeGame.Start();
            CGameScreen first = FakeGame.Screen(Unity, "Game");
            ScreenTracker.Tick();
            ScreenContext board = Navigator.Context;
            Assert.IsType<Board>(board);
            int said = Spoken.Count;
            ScreenTracker.Tick();
            Assert.Equal(said, Spoken.Count);

            // The board of another scene is another screen.
            FakeGame.Screen(Unity, "Game");
            ScreenTracker.Tick();
            Assert.NotSame(board, Navigator.Context);
            ShowAgain(first);
            ScreenTracker.Tick();
            Assert.Same(board, Navigator.Context);
        }

        [Fact]
        public void AScreenIsMadeOnceAndFoundByItsKey()
        {
            int made = 0;
            ScreenContext a = ScreenTracker.Get("MainMenu1", () => { made++; return new Blank("a"); });
            ScreenContext b = ScreenTracker.Get("MainMenu1", () => { made++; return new Blank("b"); });
            Assert.Same(a, b);
            Assert.Equal(1, made);
        }

        [Fact]
        public void AtMost64ScreensAreRememberedAndTheOneInUseKeepsItsContext()
        {
            var inUse = new Blank("in use");
            Navigator.SetContext(ScreenTracker.Get("inuse", () => inUse), announce: false);
            for (int i = 0; i < 200; i++)
            {
                ScreenTracker.Get("screen" + i, () => new Blank("screen"));
                Assert.True(ScreenTracker.CachedCount <= ScreenTracker.CacheSize, "Remembered: " + ScreenTracker.CachedCount);
            }
            Assert.Equal(64, ScreenTracker.CacheSize);
            Assert.Same(inUse, ScreenTracker.Get("inuse", () => new Blank("new")));
        }

        [Fact]
        public void AnOpenListKeepsTheKeyboardUntilItCloses()
        {
            FakeGame.Start();
            FakeGame.Screen(Unity, "Game");
            ScreenTracker.Tick();
            ScreenContext board = Navigator.Context;
            InfoPanel.Open("Things", new List<NavItem> { NavItem.Label("a", () => "a") });
            ScreenTracker.Tick();
            Assert.Same(InfoPanel.Current, Navigator.Context);
            InfoPanel.Close();
            ScreenTracker.Tick();
            Assert.Same(board, Navigator.Context);
        }
    }
}
