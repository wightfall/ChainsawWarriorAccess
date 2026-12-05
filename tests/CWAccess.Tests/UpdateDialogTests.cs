using System.Linq;
using System.Windows.Forms;
using CWAccess.Installer;
using Xunit;

namespace CWAccess.Tests
{
    /// <summary>
    /// The question before an install or update says what will happen, and a screen reader hears it when the dialog
    /// opens and again on the Yes button that answers it.
    /// </summary>
    public class UpdateDialogTests
    {
        /// <summary>A newer version on GitHub for an installed mod: an update that is downloaded.</summary>
        [Fact]
        public void AnUpdateFromGitHubAsksToDownloadIt()
        {
            using (var d = new UpdateDialog("Chainsaw Warrior Access 9.9.9 is available (you have 0.3.8).", "- more", download: true, installed: true))
            {
                Assert.Equal("Update available", d.Text);
                Assert.Equal("Chainsaw Warrior Access 9.9.9 is available (you have 0.3.8). Download and install it now?", d.AccessibleDescription);
            }
        }

        /// <summary>
        /// The version inside the setup, before the mod was ever installed: nothing is downloaded and nothing is
        /// updated, so the question and the title say install (they used to say "Update available" and "Download").
        /// </summary>
        [Fact]
        public void AFirstInstallFromTheSetupItselfIsNotCalledADownloadOrAnUpdate()
        {
            using (var d = new UpdateDialog("This setup contains Chainsaw Warrior Access 0.3.8 (the mod is not installed yet).", null, download: false, installed: false))
            {
                Assert.Equal("Install Chainsaw Warrior Access", d.Text);
                Assert.Equal("This setup contains Chainsaw Warrior Access 0.3.8 (the mod is not installed yet). Install it now?", d.AccessibleDescription);
                Assert.Equal(new[] { "This release has no notes." }, ((StatusBox)d.Controls["notes"]).Entries);
            }
        }

        /// <summary>
        /// The dialog is a dialog to screen readers, so its question (its description) is read when it opens; Yes
        /// repeats it; the notes have the focus first; Enter answers Yes and Escape No.
        /// </summary>
        [Fact]
        public void TheQuestionIsHeardWhenTheDialogOpensAndOnYes()
        {
            using (var d = new UpdateDialog("Chainsaw Warrior Access 9.9.9 is available (you have 0.3.8).", "- more", download: true, installed: true))
            {
                Assert.Equal(AccessibleRole.Dialog, d.AccessibleRole);
                Button yes = (Button)d.Controls["yes"];
                Assert.Equal(d.AccessibleDescription, yes.AccessibleDescription);
                Assert.Same(d.Controls["notes"], d.ActiveControl);
                Assert.Same(yes, d.AcceptButton);
                Assert.Same(d.Controls["no"], d.CancelButton);
                Assert.Equal(new[] { "notesLabel", "notes", "yes", "no" }, d.Controls.Cast<Control>().Where(c => c.Name != "question").OrderBy(c => c.TabIndex).Select(c => c.Name));
            }
        }

        /// <summary>An "&amp;" in the question (from a version text, say) is shown as it is, not taken as an access key.</summary>
        [Fact]
        public void AnAmpersandInTheQuestionIsPlainText()
        {
            using (var d = new UpdateDialog("Fixes & more are available.", null, download: true, installed: true))
            {
                Label question = (Label)d.Controls["question"];
                Assert.False(question.UseMnemonic);
                Assert.StartsWith("Fixes & more", question.Text);
            }
        }
    }
}
