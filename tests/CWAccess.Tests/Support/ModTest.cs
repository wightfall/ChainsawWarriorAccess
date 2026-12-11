using System;
using System.Collections.Generic;
using CWAccess.Audio;
using CWAccess.Game;
using CWAccess.Nav;
using CWAccess.Patches;
using CWAccess.Speech;

namespace CWAccess.Tests
{
    /// <summary>
    /// Base of tests that run the mod's own code. Before and after each test everything the mod keeps between calls is
    /// reset (settings, language, speech, the screen, the game); the clock stands at 100 seconds until Wait moves it;
    /// what is said and the sound cues played are recorded; Unity objects come from Unity (a FakeUnity).
    /// </summary>
    public abstract class ModTest : IDisposable
    {
        /// <summary>Unity objects of this test.</summary>
        internal readonly FakeUnity Unity = new FakeUnity();

        /// <summary>The sound cues played, in order.</summary>
        internal readonly List<Cue> Cues = new List<Cue>();

        /// <summary>The clock (seconds since the game started).</summary>
        internal float Now = 100f;

        protected ModTest()
        {
            TestState.Reset();
            Clock.Override = () => Now;
            CuePlayer.Played = (c, volume) => Cues.Add(c);
            UnityObj.Fake = Unity;
        }

        /// <summary>Lets time pass.</summary>
        internal void Wait(float seconds)
        {
            Now += seconds;
        }

        /// <summary>Everything said since the test started (or since TakeSpeech), oldest first.</summary>
        internal List<string> Spoken => new List<string>(Speaker.History);

        /// <summary>The last thing said, or null.</summary>
        internal string LastSpoken => Speaker.History.Count > 0 ? Speaker.History[Speaker.History.Count - 1] : null;

        /// <summary>What was said until now, which is then forgotten (for checking only what a later step says).</summary>
        internal List<string> TakeSpeech()
        {
            var said = new List<string>(Speaker.History);
            Speaker.History.Clear();
            Cues.Clear();
            return said;
        }

        public virtual void Dispose()
        {
            TestState.Reset();
        }
    }

    /// <summary>Puts back everything the mod and the game keep in static fields. Each class resets its own fields.</summary>
    internal static class TestState
    {
        public static void Reset()
        {
            Clock.Override = null;
            UnityObj.Fake = null;
            CuePlayer.Played = null;
            Settings.ResetForTests();
            Loc.Init(null, "en");
            Speaker.ResetForTests();
            Navigator.ResetForTests();
            InfoPanel.ResetForTests();
            ScreenTracker.ResetForTests();
            AccessController.ResetForTests();
            SettingsPanel.ResetForTests();
            GameLog.Clear();
            Dice.ResetForTests();
            FlipCardPatch.ResetForTests();
            MessageBoxPatch.ResetForTests();
            SaveLoad.ResetForTests();
            TestSandbox.ResetForTests();
            SandboxPatch.ResetForTests();
            EndScore.ResetForTests();
            Achievements.ResetForTests();
            GameText.ResetForTests();
            GameWatcher.ResetForTests();
            DebugCommands.ResetForTests();
            Perf.ResetForTests();
            R.ResetForTests();
            Log.ResetForTests();
            FakeGame.Clear();
        }
    }
}
