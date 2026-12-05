using System.Collections.Generic;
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

        private static KeyCode heldKey = KeyCode.None;
        private static float nextRepeat;

        /// <summary>The key being handled now; None outside a key press. A list can close with the key that opened it.</summary>
        internal static KeyCode CurrentKey { get; private set; }

        /// <summary>Whether Shift was held with CurrentKey.</summary>
        internal static bool CurrentShift { get; private set; }

        public static void Update()
        {
            ScreenTracker.Tick();
            GameWatcher.Tick();
            Navigator.Tick();
            DebugCommands.Tick();
            HandleInput();
        }

        /// <summary>A key from the debug command file, handled as if it was pressed.</summary>
        public static void InjectKey(KeyCode key, bool shift, bool ctrl)
        {
            OnKey(key, shift, ctrl);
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
                    // Only Up and Down repeat while held.
                    heldKey = key == KeyCode.UpArrow || key == KeyCode.DownArrow ? key : KeyCode.None;
                    nextRepeat = Clock.Now + 0.45f;
                    OnKey(key, shift, ctrl);
                    return;
                }
            }

            // Holding Up / Down repeats, like in a normal list. At the first or last item the repeat stops quietly:
            // pressing the key there already said "Top" or "Bottom".
            if (heldKey != KeyCode.None)
            {
                if (!Input.GetKey(heldKey))
                {
                    heldKey = KeyCode.None;
                }
                else if (Clock.Now >= nextRepeat)
                {
                    nextRepeat = Clock.Now + 0.12f;
                    int dir = heldKey == KeyCode.UpArrow ? -1 : 1;
                    int i = Navigator.Items.IndexOf(Navigator.Focused);
                    if (i + dir < 0 || i + dir >= Navigator.Items.Count) heldKey = KeyCode.None;
                    else Navigator.Move(dir);
                }
            }
        }

        private static void OnKey(KeyCode key, bool shift, bool ctrl)
        {
            CurrentKey = key;
            CurrentShift = shift;
            try
            {
                Dispatch(key, shift, ctrl);
            }
            finally
            {
                CurrentKey = KeyCode.None;
                CurrentShift = false;
            }
        }

        /// <summary>Tests: no key held or being handled.</summary>
        internal static void ResetForTests()
        {
            heldKey = KeyCode.None;
            nextRepeat = 0f;
            CurrentKey = KeyCode.None;
            CurrentShift = false;
        }

        private static void Dispatch(KeyCode key, bool shift, bool ctrl)
        {
            ScreenContext ctx = Navigator.Context;

            // Keys that work everywhere.
            switch (key)
            {
                case KeyCode.F1:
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
                    return;
            }
            if (ctrl && shift && key == KeyCode.D)
            {
                Diagnostics.DumpScreen();
                return;
            }
            if (ctx == null) return;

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

            // Letters jump to the next item starting with that letter (menus only; the board uses letters as commands).
            if (key >= KeyCode.A && key <= KeyCode.Z && !ctrl)
            {
                char c = (char)('a' + (key - KeyCode.A));
                if (!Navigator.TypeAhead(c)) Speaker.Say(Loc.Get("no_item_letter", char.ToUpperInvariant(c)));
            }
        }
    }
}
