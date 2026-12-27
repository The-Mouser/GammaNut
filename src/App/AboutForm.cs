using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using GammaNut.App.Controls;

namespace GammaNut.App
{
    /// <summary>The version, who made the app, and where to find it. The links open only on a click.</summary>
    internal sealed class AboutForm : Form
    {
        private readonly Icon icon = AppController.LoadIcon(new Size(48, 48));
        private int top = Theme.Px(20);

        public AboutForm()
        {
            Theme.Prepare(this);
            Text = "About GammaNut";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = Theme.Px(420, 270);

            PictureBox picture = new PictureBox { Image = icon.ToBitmap(), SizeMode = PictureBoxSizeMode.StretchImage };
            picture.SetBounds(Theme.Px(20), top, Theme.Px(48), Theme.Px(48));
            Controls.Add(picture);
            AddText("GammaNut " + Application.ProductVersion, Theme.Title, Theme.Text, 28);
            AddText("Switches NVIDIA color profiles with a hotkey", Theme.Body, Theme.Muted, 38);
            AddText("Made by PazBy Software Ltd.", Theme.Strong, Theme.Text, 22);
            AddLink("pazby.app", "https://pazby.app", 34);
            AddText("Free and open source, under the MIT license", Theme.Body, Theme.Text, 22);
            AddLink("Source code on GitHub", "https://github.com/The-Mouser/GammaNut", 22);

            Label marks = new Label
            {
                Text = "Not made or endorsed by NVIDIA or Elgato.", Font = Theme.Small, ForeColor = Theme.Muted,
                TextAlign = ContentAlignment.MiddleLeft
            };
            marks.SetBounds(Theme.Px(20), Theme.Px(218), Theme.Px(260), Theme.Px(32));
            FlatButton close = new FlatButton("Close", true) { DialogResult = DialogResult.OK };
            close.SetBounds(ClientSize.Width - Theme.Px(130), marks.Top, Theme.Px(110), Theme.Px(32));
            AcceptButton = close;
            CancelButton = close;
            Controls.Add(marks);
            Controls.Add(close);
        }

        private void AddText(string text, Font font, Color color, int height)
        {
            Place(new Label { Text = text, Font = font, ForeColor = color, TextAlign = ContentAlignment.MiddleLeft }, height);
        }

        private void AddLink(string text, string address, int height)
        {
            LinkLabel link = new LinkLabel { Text = text, LinkColor = Theme.Accent, ActiveLinkColor = Theme.Text, VisitedLinkColor = Theme.Accent };
            link.LinkClicked += delegate
            {
                try
                {
                    Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
                }
                catch (Win32Exception)
                {
                    // No browser is set up. The address is still useful.
                    AppController.Tell(address);
                }
            };
            Place(link, height);
        }

        private void Place(Control control, int height)
        {
            control.SetBounds(Theme.Px(88), top, ClientSize.Width - Theme.Px(108), Theme.Px(height));
            top += Theme.Px(height);
            Controls.Add(control);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) icon.Dispose();
            base.Dispose(disposing);
        }
    }
}
