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
    /// place, and it is said at once through the screen reader without taking the focus.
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
        /// Says a line that AppendLine added. The default is a UI Automation notification, which NVDA, JAWS and Narrator
        /// read wherever their cursor is; tests put their own here, null keeps the box silent.
        /// </summary>
        public Action<StatusBox, string> Announcer { get; set; } = ScreenReaderNotification.Raise;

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
    }

    /// <summary>
    /// A UI Automation notification: the screen reader says the text at once, its cursor and the focus stay where they
    /// are. Windows 10 1709 and later have it. .NET Framework 4.7.2 has no wrapper for it (AccessibleObject's
    /// RaiseAutomationNotification came with 4.8), so this does what that wrapper does: it raises the notification from
    /// a provider of its own that stands for the control's window. On older Windows nothing is said.
    /// </summary>
    internal static class ScreenReaderNotification
    {
        private const int NotificationKindOther = 4;
        // Every line is said, one after the other; none replaces an earlier one that is still being read.
        private const int NotificationProcessingAll = 2;
        private const string ActivityId = "CWAccessSetupEvent";
        private static bool unavailable;

        public static void Raise(Control control, string text)
        {
            if (unavailable || string.IsNullOrEmpty(text) || control == null || control.IsDisposed || !control.IsHandleCreated) return;
            try
            {
                if (!UiaClientsAreListening()) return;
                UiaRaiseNotificationEvent(new WindowProvider(control.Handle), NotificationKindOther, NotificationProcessingAll, text, ActivityId);
            }
            catch (EntryPointNotFoundException)
            {
                unavailable = true;
            }
            catch (DllNotFoundException)
            {
                unavailable = true;
            }
            catch (Exception e) when (e is COMException || e is InvalidCastException || e is MarshalDirectiveException || e is InvalidComObjectException)
            {
                // The screen reader went away meanwhile, or Windows refused the call: the line is still in the box,
                // and the setup goes on.
            }
        }

        /// <summary>UI Automation's description of an element (IRawElementProviderSimple), in its order.</summary>
        [ComImport, Guid("d6dd68d1-86fd-4332-8666-9abedea2d24c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IRawElementProviderSimple
        {
            int ProviderOptions { get; }

            [return: MarshalAs(UnmanagedType.IUnknown)]
            object GetPatternProvider(int patternId);

            object GetPropertyValue(int propertyId);

            IRawElementProviderSimple HostRawElementProvider { get; }
        }

        /// <summary>
        /// The control's window as the source of the notification. Everything about the element (its name, its kind)
        /// comes from the window itself, as for every other control of the setup.
        /// </summary>
        private sealed class WindowProvider : IRawElementProviderSimple
        {
            private const int ServerSideProvider = 0x2;
            private const int UseComThreading = 0x20;
            private readonly IntPtr hwnd;

            public WindowProvider(IntPtr hwnd)
            {
                this.hwnd = hwnd;
            }

            public int ProviderOptions => ServerSideProvider | UseComThreading;

            public object GetPatternProvider(int patternId)
            {
                return null;
            }

            public object GetPropertyValue(int propertyId)
            {
                return null;
            }

            public IRawElementProviderSimple HostRawElementProvider => UiaHostProviderFromHwnd(hwnd, out IRawElementProviderSimple host) == 0 ? host : null;
        }

        [DllImport("UIAutomationCore.dll")]
        private static extern bool UiaClientsAreListening();

        [DllImport("UIAutomationCore.dll")]
        private static extern int UiaHostProviderFromHwnd(IntPtr hwnd, out IRawElementProviderSimple provider);

        [DllImport("UIAutomationCore.dll", CharSet = CharSet.Unicode)]
        private static extern int UiaRaiseNotificationEvent(IRawElementProviderSimple provider, int notificationKind, int notificationProcessing, [MarshalAs(UnmanagedType.BStr)] string displayString, [MarshalAs(UnmanagedType.BStr)] string activityId);
    }
}
