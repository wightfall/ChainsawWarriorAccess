using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CWAccess.Audio;
using CWAccess.Nav;
using CWAccess.Patches;
using CWAccess.Screens;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The patches on loading a game and on the end of a game, and the screen shown when Steam cannot be reached: parts
    /// that were only checked in the running game. The patches are called as Harmony calls them.
    /// </summary>
    public class MenuPatchTests : ModTest
    {
        private static void Call(System.Type patch, string method, params object[] args)
        {
            patch.GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, args);
        }

        /// <summary>A slot that loads no game (the game gives up quietly) is said, with the unavailable sound.</summary>
        [Fact]
        public void ALoadThatMakesNoGameIsSaid()
        {
            FakeGame.Clear();
            Call(typeof(LoadGamePatch), "Prefix", 2);
            Assert.Equal(2, SaveLoad.LoadPending);
            Call(typeof(LoadGamePatch), "Postfix", 2);
            Assert.Equal(0, SaveLoad.LoadPending);
            Assert.Equal(Loc.Get("load_failed", 2), LastSpoken);
            Assert.Contains(Cue.Unavailable, Cues);
        }

        /// <summary>A load that makes a game says nothing of its own: the board announces the game.</summary>
        [Fact]
        public void ALoadThatMakesAGameSaysNothing()
        {
            FakeGame.Start();
            Call(typeof(LoadGamePatch), "Prefix", 1);
            Call(typeof(LoadGamePatch), "Postfix", 1);
            Assert.Equal(0, SaveLoad.LoadPending);
            Assert.Empty(Spoken);
        }

        /// <summary>A load that threw before its end is said on the next check.</summary>
        [Fact]
        public void ALoadThatStoppedHalfwayIsSaidOnTheNextCheck()
        {
            Call(typeof(LoadGamePatch), "Prefix", 3);
            SaveLoad.CheckLoad();
            Assert.Equal(Loc.Get("load_failed", 3), LastSpoken);
            TakeSpeech();
            SaveLoad.CheckLoad();
            Assert.Empty(Spoken);
        }

        /// <summary>The end of a game keeps the final score the game worked out, for the end screen to say.</summary>
        [Fact]
        public void TheEndOfAGameKeepsTheFinalScore()
        {
            var player = new PlayerStats { mnScore = 85 };
            var result = new EndScore.Result { Shown = 120, Wounds = 30, Venom = 5 };
            EndScore.Player = player;
            Call(typeof(ExitGamePatch), "Postfix", result);
            EndScore.Result kept = EndScore.Take();
            Assert.Same(result, kept);
            Assert.Equal(85, kept.Final);
            Assert.Null(EndScore.Player);
            Assert.Null(EndScore.Take());
        }

        /// <summary>When the prefix could not read the game, the end keeps nothing.</summary>
        [Fact]
        public void AnEndWithoutTheGamesNumbersKeepsNothing()
        {
            Call(typeof(ExitGamePatch), "Postfix", new object[] { null });
            Assert.Null(EndScore.Take());
        }

        /// <summary>When Steam cannot be reached the screen says what to do and offers to close the game, last.</summary>
        [Fact]
        public void TheSteamErrorScreenSaysWhatToDoAndOffersToCloseTheGame()
        {
            var screen = new SteamErrorScreen(null);
            List<NavItem> items = screen.Build();
            Assert.Equal(new[] { "steamhint", "quit" }, items.Select(i => i.Key).ToArray());
            Assert.Equal(Loc.Get("screen_SteamError_hint"), items[0].Speak());
            Assert.Equal(Loc.Role("role_button", Loc.Get("screen_SteamError_quit")), items[1].Speak());
            Assert.NotNull(items[1].Activate);
            Assert.Equal(Loc.Get("screen_SteamError"), screen.Title());
        }
    }
}
