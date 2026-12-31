using System;
using CWAccess.Game;
using CWAccess.Nav;
using CWAccess.Speech;
using UnityEngine;

namespace CWAccess
{
    /// <summary>Reads the keyboard every frame and drives the navigator and the announcements.</summary>
    internal static class AccessController
    {
        private static readonly KeyCode[] Watched =
        {
            KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.Home, KeyCode.End,
            KeyCode.PageUp, KeyCode.PageDown,
            KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Space, KeyCode.Escape, KeyCode.Backspace, KeyCode.Tab,
            KeyCode.F1, KeyCode.F2, KeyCode.F5, KeyCode.F12, KeyCode.I,
            KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4,
            KeyCode.Keypad1, KeyCode.Keypad2, KeyCode.Keypad3, KeyCode.Keypad4,
            KeyCode.A, KeyCode.B, KeyCode.C, KeyCode.D, KeyCode.E, KeyCode.F, KeyCode.G, KeyCode.H, KeyCode.J, KeyCode.K,
            KeyCode.L, KeyCode.M, KeyCode.N, KeyCode.O, KeyCode.P, KeyCode.Q, KeyCode.R, KeyCode.S, KeyCode.T, KeyCode.U,
            KeyCode.V, KeyCode.W, KeyCode.X, KeyCode.Y, KeyCode.Z,
        };

        /// <summary>
        /// A fade between screens takes about a second. One still showing after this many seconds is taken as stuck, and
        /// keys act again: better a press on the wrong screen than a game that no longer takes Enter.
        /// </summary>
        internal const float LongestFade = 5f;

        private static KeyCode heldKey = KeyCode.None;
        private static float nextRepeat;

        // When the game's fade between screens began (Clock.Now); below 0 while there is none.
        private static float fadeSince = -1f;
        private static bool fadeStuckLogged;

        /// <summary>Tests: runs on Ctrl+Shift+D instead of writing the screen to the log, which needs the engine.</summary>
        internal static Action DumpForTests;

        /// <summary>The key being handled now; None outside a key press. A list can close with the key that opened it.</summary>
        internal static KeyCode CurrentKey { get; private set; }

        /// <summary>Whether Shift was held with CurrentKey.</summary>
        internal static bool CurrentShift { get; private set; }

        public static void Update()
        {
            // The game ends inside the call that deals the last wound: that wound is said before the end screen.
            GameWatcher.TickEnded();
            ScreenTracker.Tick();
            GameWatcher.Tick();
            Navigator.Tick();
            DebugCommands.Tick();
            // Asked every frame, so a fade is timed from its start, not from the first key pressed during it.
            Fading();
            HandleInput();
        }

        /// <summary>A key from the debug command file, handled as if it was pressed.</summary>
        public static void InjectKey(KeyCode key, bool shift, bool ctrl)
        {
            OnKey(key, shift, ctrl);
        }

        /// <summary>
        /// Whether the mod acts on this key: every key it reads, and Control, which stops speech. A key binding of the
        /// game on one of them would act a second time.
        /// </summary>
        internal static bool Handles(KeyCode key)
        {
            return key == KeyCode.LeftControl || key == KeyCode.RightControl || Array.IndexOf(Watched, key) >= 0;
        }

        private static void HandleInput()
        {
            if (Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.RightControl)) Speaker.Stop();
            // Most frames no key goes down and none is held: nothing more to check.
            if (!Input.anyKeyDown && heldKey == KeyCode.None) return;

            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            if (alt) return;

            foreach (KeyCode key in Watched)
            {
                if (Input.GetKeyDown(key))
                {
                    Press(key, shift, ctrl);
                    return;
                }
            }
            if (heldKey != KeyCode.None) Hold(Input.GetKey(heldKey), shift, ctrl);
        }

        /// <summary>A key went down: it is handled at once, and Up or Down start repeating while held.</summary>
        internal static void Press(KeyCode key, bool shift, bool ctrl)
        {
            // Only Up and Down repeat while held.
            heldKey = key == KeyCode.UpArrow || key == KeyCode.DownArrow ? key : KeyCode.None;
            nextRepeat = Clock.Now + 0.45f;
            OnKey(key, shift, ctrl);
        }

        /// <summary>
        /// Every frame while Up or Down is held (down: it still is). Holding repeats the key, like in a normal list. At the
        /// first or last item the repeat stops quietly: pressing the key there already said "Top" or "Bottom".
        /// </summary>
        internal static void Hold(bool down, bool shift, bool ctrl)
        {
            if (heldKey == KeyCode.None) return;
            if (!down)
            {
                heldKey = KeyCode.None;
                return;
            }
            if (Clock.Now < nextRepeat) return;
            nextRepeat = Clock.Now + 0.12f;
            int dir = heldKey == KeyCode.UpArrow ? -1 : 1;
            int i = Navigator.Items.IndexOf(Navigator.Focused);
            if (i + dir < 0 || i + dir >= Navigator.Items.Count) heldKey = KeyCode.None;
            // As a key press, so the screen gets it first, as it gets the first press.
            else OnKey(heldKey, shift, ctrl);
        }

        private static void OnKey(KeyCode key, bool shift, bool ctrl)
        {
            CurrentKey = key;
            CurrentShift = shift;
            int linesBefore = Speaker.Lines;
            try
            {
                Dispatch(key, shift, ctrl);
            }
            catch (Exception e)
            {
                // A press that fails (a game object gone, a game update) must not end in silence: the mod may already
                // have cut the speech for the press. The reason goes to the log; the player hears that it did not work:
                // after what the press still managed to say (the game may write its result and only then fail), but not
                // after what was being said before the press.
                Log.Error("Key " + key + (shift ? " with Shift" : string.Empty) + " failed: " + e);
                Audio.CuePlayer.Play(Audio.Cue.Unavailable);
                Speaker.Output(Loc.Get("key_failed"), interrupt: Speaker.Lines == linesBefore);
            }
            finally
            {
                CurrentKey = KeyCode.None;
                CurrentShift = false;
            }
        }

        /// <summary>
        /// True while the game fades from one screen to the next (G.Transitioning), until the fade has lasted LongestFade
        /// seconds.
        /// </summary>
        internal static bool Fading()
        {
            if (!G.Transitioning)
            {
                fadeSince = -1f;
                fadeStuckLogged = false;
                return false;
            }
            float now = Clock.Now;
            if (fadeSince < 0f) fadeSince = now;
            if (now - fadeSince < LongestFade) return true;
            if (!fadeStuckLogged)
            {
                fadeStuckLogged = true;
                Log.Warn("The game's fade between screens has lasted " + LongestFade + " seconds: keys act again.");
            }
            return false;
        }

        /// <summary>
        /// Keys that press something of the game: Enter, Space and 1 to 4 (a button, a choice), F (the card on the game
        /// board, whose state may still allow it while the board fades out), Escape and Backspace (a back button, the
        /// pause menu), Shift+E (the equipment cards screen).
        /// </summary>
        internal static bool Presses(KeyCode key, bool shift)
        {
            switch (key)
            {
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                case KeyCode.Space:
                case KeyCode.Escape:
                case KeyCode.Backspace:
                case KeyCode.Alpha1:
                case KeyCode.Alpha2:
                case KeyCode.Alpha3:
                case KeyCode.Alpha4:
                case KeyCode.Keypad1:
                case KeyCode.Keypad2:
                case KeyCode.Keypad3:
                case KeyCode.Keypad4:
                case KeyCode.F:
                    return true;
                case KeyCode.E:
                    return shift;
                default:
                    return false;
            }
        }

        /// <summary>Tests: no key held or being handled, no fade timed.</summary>
        internal static void ResetForTests()
        {
            heldKey = KeyCode.None;
            nextRepeat = 0f;
            CurrentKey = KeyCode.None;
            CurrentShift = false;
            fadeSince = -1f;
            fadeStuckLogged = false;
            DumpForTests = null;
        }

        private static void Dispatch(KeyCode key, bool shift, bool ctrl)
        {
            ScreenContext ctx = Navigator.Context;

            // Keys that work everywhere, also while the game fades: none of them presses anything of the game.
            switch (key)
            {
                case KeyCode.F1:
                    // Shift+F1 and F2 pressed again close their list: InfoPanel.Open knows the key that opened each list.
                    if (shift) KeyHelp.ShowAll(ctx);
                    else KeyHelp.SayScreen(ctx);
                    return;
                case KeyCode.F2:
                    SettingsPanel.Open();
                    return;
                case KeyCode.F12:
                    // The speech thread looks for the screen reader again and the result is said when it is known.
                    Speaker.Detect(announce: true);
                    return;
                case KeyCode.F5:
                    if (ctx != null) Navigator.AnnounceScreen(interrupt: true);
                    else Speaker.Say(Loc.Get("nothing_here"));
                    return;
            }
            if (ctrl && shift && key == KeyCode.D)
            {
                if (DumpForTests != null) DumpForTests();
                else Diagnostics.DumpScreen();
                return;
            }
            if (ctx == null) return;

            // While the game fades from one screen to the next, a press would land on the screen that is going away, or
            // on one not said yet. The mod's own lists are not the game's: they work as usual.
            if (Presses(key, shift) && !(ctx is InfoPanel) && Fading())
            {
                Speaker.Say(Loc.Get("wait_fade"));
                return;
            }

            if (ctx.HandleKey(key, shift, ctrl)) return;

            switch (key)
            {
                case KeyCode.UpArrow:
                    Navigator.Move(-1);
                    return;
                case KeyCode.DownArrow:
                    Navigator.Move(1);
                    return;
                case KeyCode.Tab:
                    Navigator.Move(shift ? -1 : 1);
                    return;
                case KeyCode.Home:
                    Navigator.Home();
                    return;
                case KeyCode.End:
                    Navigator.End();
                    return;
                case KeyCode.PageUp:
                    Navigator.Page(-1);
                    return;
                case KeyCode.PageDown:
                    Navigator.Page(1);
                    return;
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    Navigator.Activate();
                    return;
                case KeyCode.Space:
                    Navigator.ToggleFocused();
                    return;
                case KeyCode.LeftArrow:
                    Navigator.Adjust(-1);
                    return;
                case KeyCode.RightArrow:
                    Navigator.Adjust(1);
                    return;
                case KeyCode.I:
                    Navigator.Details();
                    return;
                case KeyCode.Escape:
                case KeyCode.Backspace:
                    if (!ctx.Back() && key == KeyCode.Escape) Speaker.Say(Loc.Get("no_back"));
                    return;
            }

            // Letters jump to the next item starting with that letter, in every list: menus, card screens, the mod's own
            // lists, and the game board, whose letter commands it took above. With Control a letter is left alone.
            if (key >= KeyCode.A && key <= KeyCode.Z && !ctrl)
            {
                char c = (char)('a' + (key - KeyCode.A));
                if (!Navigator.TypeAhead(c)) Speaker.Say(Loc.Get("no_item_letter", char.ToUpperInvariant(c)));
            }
        }
    }
}
