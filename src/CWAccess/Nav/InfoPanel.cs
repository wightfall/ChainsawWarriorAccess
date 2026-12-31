using System.Collections.Generic;
using CWAccess.Audio;
using CWAccess.Speech;
using UnityEngine;

namespace CWAccess.Nav
{
    /// <summary>
    /// A list that exists only in speech (equipment, event log, key help, settings). It sits on top of the current
    /// screen until Escape, or the key that opened it, closes it; the game keeps running underneath. A list opened from
    /// another list goes on top of it, and closing it goes back to that list. The screen or list underneath keeps its
    /// focus.
    /// </summary>
    internal sealed class InfoPanel : ScreenContext
    {
        // The lists open now, oldest first; the last one has the keyboard.
        private static readonly List<InfoPanel> stack = new List<InfoPanel>();
        private static int opened;
        private readonly System.Func<string> title;
        private readonly List<NavItem> items;
        private readonly bool startAtEnd;
        private readonly int number;
        private readonly string help;

        // The key that opened the list (None: no key closes it) and whether Shift was held with it.
        private KeyCode key;
        private bool shift;

        // What the list was opened over (a screen or another list) and where the focus was there.
        private ScreenContext below;
        private FocusMark belowFocus;

        private InfoPanel(System.Func<string> title, List<NavItem> items, bool startAtEnd, string help)
        {
            this.title = title;
            this.items = items;
            this.startAtEnd = startAtEnd;
            this.help = help;
            number = ++opened;
        }

        /// <summary>The list that has the keyboard (the newest one open), or null.</summary>
        public static InfoPanel Current => stack.Count > 0 ? stack[stack.Count - 1] : null;

        public static void Open(string title, List<NavItem> items, bool startAtEnd = false, string help = null)
        {
            Open(() => title, items, startAtEnd, help);
        }

        /// <summary>
        /// A panel whose title is looked up each time it is spoken (it follows a language change).
        /// help: the text key of its keys for F1 (null: worked out from its items).
        /// The key being handled (E, L, Shift+F1, F2) becomes the list's own key: pressed again it closes the list.
        /// </summary>
        public static void Open(System.Func<string> title, List<NavItem> items, bool startAtEnd = false, string help = null)
        {
            KeyCode key = OwnKey(AccessController.CurrentKey);
            bool shift = key != KeyCode.None && AccessController.CurrentShift;
            // The key of a list that is open already. F1 and F2 come here before any list sees them: on their own list
            // they close it, under another list they go back to theirs (closing the lists above it).
            int at = key == KeyCode.None ? -1 : stack.FindLastIndex(p => p.key == key && p.shift == shift);
            if (at >= 0)
            {
                CloseDownTo(at == stack.Count - 1 ? at : at + 1);
                return;
            }
            var panel = new InfoPanel(title, items ?? new List<NavItem>(), startAtEnd, help)
            {
                key = key,
                shift = shift,
                below = Navigator.Context,
                belowFocus = Navigator.MarkFocus(),
            };
            stack.Add(panel);
            Speaker.Stop();
            CuePlayer.Play(Cue.PanelOpen);
            Navigator.SetContext(panel, announce: false);
            Navigator.AnnounceScreen(interrupt: true);
        }

        /// <summary>Tests: no list open.</summary>
        internal static void ResetForTests()
        {
            stack.Clear();
            opened = 0;
        }

        /// <summary>Closes the list that has the keyboard and goes back to the list or screen under it.</summary>
        public static void Close()
        {
            if (stack.Count > 0) CloseDownTo(stack.Count - 1);
        }

        /// <summary>Closes lists until only this many are open, then goes back to what is under the closed ones.</summary>
        private static void CloseDownTo(int keep)
        {
            InfoPanel lowest = null;
            while (stack.Count > keep && stack.Count > 0)
            {
                lowest = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);
            }
            if (lowest == null) return;
            CuePlayer.Play(Cue.PanelClose);
            Speaker.Say(Loc.Get("panel_closed"));
            GoBackFrom(lowest);
        }

        /// <summary>
        /// Back to what the closed list was opened over, its focus where it was. "Closed." is said first; the item is
        /// queued after it, so it does not cut "Closed." off.
        /// </summary>
        private static void GoBackFrom(InfoPanel closed)
        {
            InfoPanel list = Current;
            if (list != null)
            {
                Navigator.SetContext(list, announce: false, back: closed.belowFocus);
                Speaker.Queue(Navigator.FocusedText());
                return;
            }
            // The game may have gone on to another screen while the list was open. When no screen can be found (a scene
            // is loading) the screen the list was opened over is used; the tracker moves on once there is one.
            ScreenContext before = closed.below is InfoPanel ? null : closed.below;
            ScreenContext screen = ScreenTracker.Detect() ?? before;
            if (screen == null)
            {
                Navigator.SetContext(null, announce: false);
                return;
            }
            if (before != null && screen.Id == before.Id)
            {
                Navigator.SetContext(screen, announce: false, back: closed.belowFocus);
                screen.OnListClosed();
                Speaker.Queue(Navigator.FocusedText());
                return;
            }
            // Another screen: said as when it opens.
            Navigator.SetContext(screen, announce: true);
        }

        /// <summary>The key as a list's own key; None for keys that also work inside lists (moving, Enter, Escape, I...).</summary>
        private static KeyCode OwnKey(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.UpArrow:
                case KeyCode.DownArrow:
                case KeyCode.LeftArrow:
                case KeyCode.RightArrow:
                case KeyCode.Home:
                case KeyCode.End:
                case KeyCode.PageUp:
                case KeyCode.PageDown:
                case KeyCode.Tab:
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                case KeyCode.Space:
                case KeyCode.Escape:
                case KeyCode.Backspace:
                case KeyCode.I:
                case KeyCode.F5:
                case KeyCode.F12:
                    return KeyCode.None;
                default:
                    return key;
            }
        }

        public override string Id => "panel:" + number;

        public override string Title()
        {
            return items.Count == 1 ? Loc.Get("panel_title_one", title()) : Loc.Get("panel_title", title(), items.Count);
        }

        public override List<NavItem> Build()
        {
            return items;
        }

        public override int InitialFocus(List<NavItem> list)
        {
            return startAtEnd ? list.Count - 1 : 0;
        }

        public override float RefreshInterval => 3600f;

        public override bool HandleKey(KeyCode key, bool shift, bool ctrl)
        {
            // Pressing the key that opened the list again closes it (E for the equipment, L for the log).
            if (ctrl || this.key == KeyCode.None || key != this.key || shift != this.shift) return false;
            if (!ReferenceEquals(this, Current)) return false;
            Close();
            return true;
        }

        public override bool Back()
        {
            Close();
            return true;
        }

        /// <summary>The Shift+F1 list itself: F1 there does not point to Shift+F1.</summary>
        public override bool IsKeyList => help == "help_panel_keys";

        public override List<string> HelpLines(IList<NavItem> list)
        {
            return KeyHelp.ForPanel(help, list);
        }
    }
}
