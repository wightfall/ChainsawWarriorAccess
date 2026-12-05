using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CWAccess.Installer
{
    /// <summary>
    /// "Update available" (or, before the first install, "Install Chainsaw Warrior Access"): the question, then what is
    /// new as a list (one line per item, focused first so a screen reader reads it line by line with the arrow keys),
    /// then Yes and No. Enter answers Yes, Escape No. The dialog and its Yes button carry the question as their
    /// description, so it is heard when the dialog opens and again on the button that answers it.
    /// </summary>
    public sealed class UpdateDialog : Form
    {
        private readonly Label question = new Label();
        private readonly Label notesLabel = new Label();
        private readonly StatusBox notes = new StatusBox();
        private readonly Button yes = new Button();
        private readonly Button no = new Button();

        /// <summary>An update downloaded from GitHub for an installed mod.</summary>
        public UpdateDialog(string headline, string releaseNotes)
            : this(headline, releaseNotes, download: true, installed: true)
        {
        }

        /// <param name="headline">What is offered and what is installed now.</param>
        /// <param name="releaseNotes">The release's notes (Markdown); null or empty when it has none.</param>
        /// <param name="download">The version comes from GitHub; false when it is inside this setup.</param>
        /// <param name="installed">A version of the mod is installed; false before its first install.</param>
        public UpdateDialog(string headline, string releaseNotes, bool download, bool installed)
        {
            Font = new Font("Segoe UI", 10f);
            Text = installed ? SetupText.T("upd_title", "Update available") : SetupText.T("upd_title_install", "Install Chainsaw Warrior Access");
            ClientSize = new Size(640, 460);
            MinimumSize = new Size(480, 360);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            // Screen readers read the description of a dialog when it opens.
            AccessibleRole = AccessibleRole.Dialog;

            // Nothing needs downloading when the version is inside this setup.
            string ask = download ? SetupText.T("upd_question", "Download and install it now?") : SetupText.T("upd_question_contained", "Install it now?");
            question.Text = headline + " " + ask;
            // Plain text: an "&" in it is not an access key.
            question.UseMnemonic = false;
            question.SetBounds(12, 12, 616, 46);
            question.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            notesLabel.Text = SetupText.T("upd_notes_label", "&What's new:");
            notesLabel.AutoSize = true;
            notesLabel.Location = new Point(12, 64);

            notes.SetBounds(12, 88, 616, 300);
            notes.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            notes.AccessibleName = SetupText.T("upd_notes", "What's new");
            List<string> lines = ReleaseNotes.Lines(releaseNotes);
            if (lines.Count == 0) lines.Add(SetupText.T("upd_no_notes", "This release has no notes."));
            notes.SetLines(lines);

            yes.Text = SetupText.T("yes", "&Yes");
            yes.DialogResult = DialogResult.Yes;
            yes.SetBounds(12, 404, 150, 40);
            yes.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            yes.AccessibleDescription = question.Text;
            no.Text = SetupText.T("no", "&No");
            no.DialogResult = DialogResult.No;
            no.SetBounds(172, 404, 150, 40);
            no.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;

            question.Name = "question";
            notesLabel.Name = "notesLabel";
            notes.Name = "notes";
            yes.Name = "yes";
            no.Name = "no";
            question.TabIndex = 0;
            notesLabel.TabIndex = 1;
            notes.TabIndex = 2;
            yes.TabIndex = 3;
            no.TabIndex = 4;
            Controls.AddRange(new Control[] { question, notesLabel, notes, yes, no });
            AcceptButton = yes;
            CancelButton = no;
            AccessibleDescription = question.Text;
            ActiveControl = notes;
            Shown += (s, e) =>
            {
                notes.Focus();
                notes.ToTop();
            };
        }

        /// <summary>Shows the question for an update from GitHub; true when the player chose Yes.</summary>
        public static bool Ask(IWin32Window owner, string headline, string releaseNotes)
        {
            return Ask(owner, headline, releaseNotes, download: true, installed: true);
        }

        /// <summary>Shows the question; true when the player chose Yes.</summary>
        public static bool Ask(IWin32Window owner, string headline, string releaseNotes, bool download, bool installed)
        {
            using (var d = new UpdateDialog(headline, releaseNotes, download, installed)) return d.ShowDialog(owner) == DialogResult.Yes;
        }
    }
}
