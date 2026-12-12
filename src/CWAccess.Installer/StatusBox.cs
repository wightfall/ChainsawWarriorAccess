using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CWAccess.Installer
{
    /// <summary>
    /// A read-only text box of several lines (the setup's events, the What's new of an update). A screen reader reads it
    /// line by line with the arrow keys. A new line goes at the end without moving the cursor, so the reader keeps its
    /// place, and it is said at once through the screen reader without taking the focus (through <see cref="Live"/>).
    /// </summary>
    public sealed class StatusBox : TextBox
    {
        private readonly List<string> lines = new List<string>();

        public StatusBox()
        {
            Multiline = true;
            ReadOnly = true;
            WordWrap = true;
            ScrollBars = ScrollBars.Vertical;
            TabStop = true;
            // Read-only boxes are grey by default; this one is meant to be read.
            BackColor = SystemColors.Window;
            // A text box selects all of its text the first time it gets the focus unless the program placed the
            // cursor; a screen reader would then read every line as selected.
            Select(0, 0);
        }

        /// <summary>
        /// The label the new lines are read out through. The window puts it in as its last control: an empty label before
        /// another control would give that control its name for some screen readers. Without a window it says nothing.
        /// </summary>
        public LiveRegion Live { get; } = new LiveRegion();

        /// <summary>
        /// Says a line that AppendLine added. The default has <see cref="Live"/> say it; tests put their own here, null
        /// keeps the box silent.
        /// </summary>
        public Action<StatusBox, string> Announcer { get; set; } = (box, line) => box.Live.Say(line);

        /// <summary>The lines shown, oldest first.</summary>
        public IList<string> Entries => lines.AsReadOnly();

        /// <summary>Adds a line at the end and has it read out; the cursor and any selection stay where they are.</summary>
        public void AppendLine(string line)
        {
            line = line ?? string.Empty;
            lines.Add(line);
            int start = SelectionStart, length = SelectionLength;
            if (IsHandleCreated)
            {
                // Insert at the end instead of replacing the text: a new text would put the cursor back on the first
                // line, and the reader would lose its place.
                Select(TextLength, 0);
                SelectedText = (lines.Count > 1 ? "\r\n" : string.Empty) + line;
            }
            else
            {
                Text = Join(lines);
            }
            Select(start, length);
            Announcer?.Invoke(this, line);
        }

        /// <summary>Replaces all lines without reading them out; the cursor goes to the first line.</summary>
        public void SetLines(IEnumerable<string> newLines)
        {
            lines.Clear();
            foreach (string l in newLines) lines.Add(l ?? string.Empty);
            Text = Join(lines);
            ToTop();
        }

        /// <summary>The text for the lines: one per row, Windows line breaks.</summary>
        public static string Join(IEnumerable<string> rows)
        {
            return string.Join("\r\n", new List<string>(rows).ToArray());
        }

        /// <summary>Puts the cursor on the first line and scrolls there.</summary>
        public void ToTop()
        {
            SelectionStart = 0;
            SelectionLength = 0;
            if (IsHandleCreated) ScrollToCaret();
        }

        protected override void Dispose(bool disposing)
        {
            // A window that holds the label disposes it with its other controls.
            if (disposing && Live.Parent == null) Live.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// A label nobody sees that screen readers read out when it gets new text: a Win32 live region. NVDA, JAWS and
    /// Narrator say it at once while its window is in front, wherever their cursor is, and the focus stays where it is.
    /// (NVDA does not read UI Automation notifications from a Windows Forms window, so the setup does not use them.)
    /// Lines that come together are said together: a screen reader reads the label when it gets to the change, so a
    /// second line put in at once would replace the first before it was read.
    /// </summary>
    public sealed class LiveRegion : Label
    {
        /// <summary>How long a line waits for the ones that come with it, in milliseconds.</summary>
        public const int GatherMilliseconds = 150;

        private const uint EventObjectLiveRegionChanged = 0x8019;
        private const int ObjIdClient = -4;
        private const int ChildIdSelf = 0;
        private const int LivePolite = 1;
        private static readonly Guid LiveSettingProperty = new Guid("c12bcd8e-2a8e-4950-8ae7-3625111d58eb");

        private readonly List<string> waiting = new List<string>();
        private readonly Timer timer = new Timer { Interval = GatherMilliseconds };
        private IntPtr marked;

        public LiveRegion()
        {
            // A line is read as it is: "&" is not an access key.
            UseMnemonic = false;
            AutoSize = false;
            TabStop = false;
            // No size: the lines are on the screen in the events box already. The label stays visible, because a hidden
            // one is skipped by some screen readers.
            SetBounds(0, 0, 0, 0);
            timer.Tick += (s, e) => SayWaiting();
        }

        /// <summary>The lines waiting to be said, oldest first.</summary>
        public IList<string> Waiting => waiting.AsReadOnly();

        /// <summary>Has a line said shortly, together with the lines that come within <see cref="GatherMilliseconds"/>.</summary>
        public void Say(string line)
        {
            if (IsDisposed || string.IsNullOrEmpty(line)) return;
            waiting.Add(line);
            if (!timer.Enabled) timer.Start();
        }

        /// <summary>
        /// Says the waiting lines now, one per row. Only in a window that is on the screen: a label in no window would
        /// become a window of its own, which no screen reader reads.
        /// </summary>
        public void SayWaiting()
        {
            timer.Stop();
            if (IsDisposed || waiting.Count == 0) return;
            string text = string.Join("\n", waiting.ToArray());
            waiting.Clear();
            if (Parent == null) return;
            Text = text;
            if (IsHandleCreated) NotifyWinEvent(EventObjectLiveRegionChanged, Handle, ObjIdClient, ChildIdSelf);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            marked = Handle;
            Mark(marked, true);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (marked != IntPtr.Zero) Mark(marked, false);
            marked = IntPtr.Zero;
            base.OnHandleDestroyed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                waiting.Clear();
            }
            base.Dispose(disposing);
        }

        /// <summary>
        /// Marks the label's window as a polite live region (Direct Annotation), or takes the mark off again. UI Automation
        /// readers such as Narrator look for the mark; NVDA reads the label without it. Without it the setup goes on.
        /// </summary>
        private static void Mark(IntPtr hwnd, bool live)
        {
            try
            {
                var services = (IAccPropServices)new AccPropServices();
                try
                {
                    if (live) services.SetHwndProp(hwnd, ObjIdClient, ChildIdSelf, LiveSettingProperty, LivePolite);
                    else services.ClearHwndProps(hwnd, ObjIdClient, ChildIdSelf, new[] { LiveSettingProperty }, 1);
                }
                finally
                {
                    Marshal.ReleaseComObject(services);
                }
            }
            catch (Exception e) when (e is ExternalException || e is InvalidCastException || e is ArgumentException || e is NotImplementedException || e is UnauthorizedAccessException)
            {
                // An older Windows that does not know the property, or no annotation service: NVDA still reads the label.
            }
        }

        [DllImport("user32.dll")]
        private static extern void NotifyWinEvent(uint eventId, IntPtr hwnd, int idObject, int idChild);

        [ComImport, Guid("b5f8350b-0548-48b1-a6ee-88bd00b4a5e7")]
        private class AccPropServices
        {
        }

        /// <summary>Windows' annotation service (IAccPropServices), its methods up to ClearHwndProps in their order.</summary>
        [ComImport, Guid("6e26e776-04f0-495d-80e4-3330352e3169"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAccPropServices
        {
            void SetPropValue(IntPtr idString, int idStringLength, Guid idProp, [MarshalAs(UnmanagedType.Struct)] object value);

            void SetPropServer(IntPtr idString, int idStringLength, IntPtr props, int count, IntPtr server, int scope);

            void ClearProps(IntPtr idString, int idStringLength, IntPtr props, int count);

            void SetHwndProp(IntPtr hwnd, int idObject, int idChild, Guid idProp, [MarshalAs(UnmanagedType.Struct)] object value);

            void SetHwndPropStr(IntPtr hwnd, int idObject, int idChild, Guid idProp, [MarshalAs(UnmanagedType.LPWStr)] string value);

            void SetHwndPropServer(IntPtr hwnd, int idObject, int idChild, IntPtr props, int count, IntPtr server, int scope);

            void ClearHwndProps(IntPtr hwnd, int idObject, int idChild, [MarshalAs(UnmanagedType.LPArray)] Guid[] props, int count);
        }
    }
}
