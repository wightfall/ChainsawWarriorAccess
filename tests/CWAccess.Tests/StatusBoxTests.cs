using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using CWAccess.Installer;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The setup's events and the What's new of an update: read-only boxes of lines. New events are added at the end
    /// and read out without moving the reader's cursor.
    /// </summary>
    public class StatusBoxTests
    {
        /// <summary>Runs a test that makes real windows on a thread of its own, as a Windows Forms program does.</summary>
        private static void OnWindowThread(Action test)
        {
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    test();
                }
                catch (Exception e)
                {
                    error = e;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (error != null) ExceptionDispatchInfo.Capture(error).Throw();
        }

        /// <summary>The player gets the events in the order they happened, and the cursor starts on the first line.</summary>
        [Fact]
        public void AddedLinesComeLastAndTheCursorStaysOnTheFirstLine()
        {
            using (var box = new StatusBox { Announcer = null })
            {
                box.AppendLine("Game folder: D:/Games");
                box.AppendLine("Installed mod version: 0.3.3.");
                box.AppendLine("Checking GitHub for updates...");
                Assert.Equal(new[] { "Game folder: D:/Games", "Installed mod version: 0.3.3.", "Checking GitHub for updates..." }, box.Entries);
                Assert.Equal(StatusBox.Join(box.Entries), box.Text);
                Assert.Equal(0, box.SelectionStart);
                Assert.Equal(0, box.SelectionLength);
            }
        }

        /// <summary>The box is read with the arrow keys and reached with Tab, and nobody can type into it.</summary>
        [Fact]
        public void ItIsAReadOnlyBoxOfSeveralLinesThatTabReaches()
        {
            using (var box = new StatusBox())
            {
                Assert.True(box.ReadOnly);
                Assert.True(box.Multiline);
                Assert.True(box.TabStop);
                Assert.Equal(ScrollBars.Vertical, box.ScrollBars);
            }
        }

        /// <summary>What's new shows exactly the notes of the release, cursor on the first line.</summary>
        [Fact]
        public void SetLinesReplacesEverything()
        {
            using (var box = new StatusBox { Announcer = null })
            {
                box.AppendLine("old");
                box.SetLines(new[] { "New in 0.3.4", "- one", null });
                Assert.Equal(new[] { "New in 0.3.4", "- one", string.Empty }, box.Entries);
                Assert.Equal("New in 0.3.4\r\n- one\r\n", box.Text);
                Assert.Equal(0, box.SelectionStart);
            }
        }

        /// <summary>An update's notes are shown line by line, and the list comes before the buttons.</summary>
        [Fact]
        public void WhatsNewShowsTheNotesLineByLineInTheBox()
        {
            using (var d = new UpdateDialog("Chainsaw Warrior Access 9.9.9 is available.", "## New\n- **Thai** language\n- more"))
            {
                StatusBox notes = d.Controls.OfType<StatusBox>().Single();
                Assert.Equal(new[] { "New", "- Thai language", "- more" }, notes.Entries);
                Assert.Equal(0, notes.SelectionStart);
                Assert.True(notes.TabIndex < d.Controls.OfType<Button>().Min(b => b.TabIndex));
            }
        }

        /// <summary>
        /// A player reading the third event with the arrow keys stays on it while new events arrive (the old box put
        /// the cursor back on the first line with every event).
        /// </summary>
        [Fact]
        public void ANewLineLeavesTheReadersCursorWhereItIs()
        {
            OnWindowThread(() =>
            {
                using (var box = new StatusBox { Announcer = null })
                {
                    Assert.NotEqual(IntPtr.Zero, box.Handle);
                    box.AppendLine("Game folder: D:/Games");
                    box.AppendLine("Installed mod version: 0.3.7.");
                    box.AppendLine("Checking GitHub for updates...");
                    int third = box.Text.IndexOf("Checking", StringComparison.Ordinal);
                    box.Select(third + 3, 0);
                    box.AppendLine("Newest version on GitHub: 0.3.8.");
                    box.AppendLine("Downloading ChainsawWarriorAccess-v0.3.8.zip...");
                    Assert.Equal(third + 3, box.SelectionStart);
                    Assert.Equal(0, box.SelectionLength);
                    Assert.Equal(StatusBox.Join(box.Entries), box.Text);
                    Assert.Equal(5, box.Lines.Length);
                }
            });
        }

        /// <summary>Text the player selected (to copy an error, say) stays selected while events arrive.</summary>
        [Fact]
        public void ANewLineKeepsTheReadersSelection()
        {
            OnWindowThread(() =>
            {
                using (var box = new StatusBox { Announcer = null })
                {
                    Assert.NotEqual(IntPtr.Zero, box.Handle);
                    box.AppendLine("Installation failed: the disk is full");
                    box.Select(0, 19);
                    box.AppendLine("Could not reach GitHub: timeout");
                    Assert.Equal("Installation failed", box.SelectedText);
                    Assert.Equal("Installation failed: the disk is full\r\nCould not reach GitHub: timeout", box.Text);
                }
            });
        }

        /// <summary>An empty event still takes a line of its own, so later events are not glued to the one before.</summary>
        [Fact]
        public void AnEmptyLineStillTakesALineOfItsOwn()
        {
            OnWindowThread(() =>
            {
                using (var box = new StatusBox { Announcer = null })
                {
                    Assert.NotEqual(IntPtr.Zero, box.Handle);
                    box.AppendLine(string.Empty);
                    box.AppendLine("second");
                    box.AppendLine(null);
                    box.AppendLine("fourth");
                    Assert.Equal("\r\nsecond\r\n\r\nfourth", box.Text);
                    Assert.Equal(new[] { string.Empty, "second", string.Empty, "fourth" }, box.Entries);
                }
            });
        }

        /// <summary>Each new event is read out once, as it happens; a What's new list is not read out at once.</summary>
        [Fact]
        public void EachNewLineIsReadOutButReplacedLinesAreNot()
        {
            var said = new List<string>();
            using (var box = new StatusBox())
            {
                box.Announcer = (b, line) =>
                {
                    Assert.Same(box, b);
                    said.Add(line);
                };
                box.AppendLine("Checking GitHub for updates...");
                box.AppendLine(null);
                box.SetLines(new[] { "New in 0.3.9", "- more" });
                box.AppendLine("Newest version on GitHub: 0.3.9.");
            }
            Assert.Equal(new[] { "Checking GitHub for updates...", string.Empty, "Newest version on GitHub: 0.3.9." }, said);
        }

        /// <summary>
        /// The box's own announcement puts each new line on its live label. Lines that come together are said together,
        /// one per row, since a screen reader reads the label only when it gets to the change; an empty line is not said.
        /// </summary>
        [Fact]
        public void LinesThatComeTogetherAreSaidTogetherThroughTheLiveLabel()
        {
            OnWindowThread(() =>
            {
                using (var form = new Form())
                using (var box = new StatusBox())
                {
                    form.Controls.Add(box);
                    form.Controls.Add(box.Live);
                    box.AppendLine("Checking GitHub for updates...");
                    box.AppendLine(null);
                    box.AppendLine("Newest version on GitHub: 0.3.9.");
                    Assert.Equal(new[] { "Checking GitHub for updates...", "Newest version on GitHub: 0.3.9." }, box.Live.Waiting);
                    box.Live.SayWaiting();
                    Assert.Equal("Checking GitHub for updates...\nNewest version on GitHub: 0.3.9.", box.Live.Text);
                    Assert.Empty(box.Live.Waiting);
                    box.AppendLine("Downloading & installing 0.3.9...");
                    box.Live.SayWaiting();
                    Assert.Equal("Downloading & installing 0.3.9...", box.Live.Text);
                    // Nothing waiting: the label keeps what it said last.
                    box.Live.SayWaiting();
                    Assert.Equal("Downloading & installing 0.3.9...", box.Live.Text);
                }
            });
        }

        /// <summary>
        /// A label in no window says nothing and makes no window of its own (the What's new box never reads out); "&amp;"
        /// in a line is read as it is, and the label is not drawn and not reached with Tab.
        /// </summary>
        [Fact]
        public void ALiveLabelOutsideAWindowStaysSilent()
        {
            OnWindowThread(() =>
            {
                using (var live = new LiveRegion())
                {
                    Assert.False(live.UseMnemonic);
                    Assert.False(live.TabStop);
                    Assert.Equal(System.Drawing.Size.Empty, live.Size);
                    live.Say("nobody hears this");
                    live.SayWaiting();
                    Assert.Empty(live.Waiting);
                    Assert.Equal(string.Empty, live.Text);
                    Assert.False(live.IsHandleCreated);
                }
            });
        }

        /// <summary>The real announcement never stops the setup: not before the box has a window, not with one.</summary>
        [Fact]
        public void TheScreenReaderAnnouncementIsSafeWithAndWithoutAWindow()
        {
            OnWindowThread(() =>
            {
                using (var box = new StatusBox())
                {
                    Assert.NotNull(box.Announcer);
                    box.AppendLine("before the window exists");
                    Assert.NotEqual(IntPtr.Zero, box.Handle);
                    box.AppendLine("with a window");
                    box.Announcer(box, string.Empty);
                    Assert.Equal(2, box.Entries.Count);
                }
                using (var form = new Form())
                using (var box = new StatusBox())
                {
                    form.Controls.Add(box);
                    form.Controls.Add(box.Live);
                    Assert.NotEqual(IntPtr.Zero, form.Handle);
                    Assert.NotEqual(IntPtr.Zero, box.Live.Handle);
                    box.AppendLine("in a window");
                    box.Live.SayWaiting();
                    Assert.Equal("in a window", box.Live.Text);
                }
                var disposed = new StatusBox();
                disposed.Dispose();
                disposed.Announcer(disposed, "after closing");
                Assert.Empty(disposed.Live.Waiting);
            });
        }
    }
}
