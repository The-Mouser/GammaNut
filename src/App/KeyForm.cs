using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using GammaNut.App.Controls;
using GammaNut.Core;

namespace GammaNut.App
{
    /// <summary>Chooses the icon and the text of one profile's stream deck key.</summary>
    internal sealed class KeyForm : Form
    {
        private const int IconsPerRow = 8;

        private readonly Profile profile;
        private readonly PictureBox preview = new PictureBox();
        private readonly Dictionary<string, FlatButton> icons = new Dictionary<string, FlatButton>();
        private readonly FlatButton ownPicture = new FlatButton("My own picture...", false);
        private readonly TextBox text = new TextBox();
        private readonly Label problem = new Label();
        private readonly ToolTip tips = new ToolTip();

        /// <param name="picture">The user's own picture that the key has now, or null.</param>
        public KeyForm(Profile profile, Bitmap picture)
        {
            this.profile = profile;
            ChosenIcon = picture == null && KeyIcons.IsPicture(profile.KeyIcon) ? KeyIcons.Curve : profile.KeyIcon;
            Picture = picture == null ? null : new Bitmap(picture);

            Theme.Prepare(this);
            Text = "Stream Deck key for " + profile.Name;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = Theme.Px(570, 356);
            int pad = Theme.Px(20);
            int side = Theme.Px(144);
            int left = pad + side + Theme.Px(24);
            int width = ClientSize.Width - pad - left;

            preview.SetBounds(pad, Theme.Px(42), side, side);
            preview.SizeMode = PictureBoxSizeMode.StretchImage;
            preview.Paint += DrawText;
            AddLabel("Preview", pad, Theme.Px(16), side);

            AddLabel("Icon", left, Theme.Px(16), width);
            int step = width / IconsPerRow;
            for (int i = 0; i < KeyIcons.BuiltIn.Length; i++)
            {
                AddIcon(KeyIcons.BuiltIn[i], left + i % IconsPerRow * step, Theme.Px(42) + i / IconsPerRow * step, step - Theme.Px(4));
            }
            int below = Theme.Px(42) + (KeyIcons.BuiltIn.Length + IconsPerRow - 1) / IconsPerRow * step + Theme.Px(4);
            ownPicture.SetBounds(left, below, Theme.Px(150), Theme.Px(32));
            ownPicture.Click += delegate { OpenPicture(); };

            AddLabel("Text (leave it empty for a key without text)", left, below + Theme.Px(44), width);
            Panel frame = new Panel { BackColor = Theme.Field, BorderStyle = BorderStyle.FixedSingle };
            frame.SetBounds(left, below + Theme.Px(66), width, Theme.Px(32));
            text.BorderStyle = BorderStyle.None;
            text.BackColor = Theme.Field;
            text.ForeColor = Theme.Text;
            text.MaxLength = Profile.MaxNameLength;
            text.AccessibleName = "Key text";
            text.Text = profile.KeyText ?? profile.Name;
            text.SetBounds(Theme.Px(8), (Theme.Px(30) - text.PreferredHeight) / 2, width - Theme.Px(18), text.PreferredHeight);
            text.TextChanged += delegate { ShowPreview(); };
            frame.Controls.Add(text);

            problem.SetBounds(pad, Theme.Px(262), ClientSize.Width - 2 * pad, Theme.Px(38));
            ShowHint();

            FlatButton save = new FlatButton("Save", true) { DialogResult = DialogResult.OK };
            save.SetBounds(ClientSize.Width - pad - Theme.Px(110), Theme.Px(306), Theme.Px(110), Theme.Px(32));
            FlatButton cancel = new FlatButton("Cancel", false) { DialogResult = DialogResult.Cancel };
            cancel.SetBounds(save.Left - Theme.Px(118), save.Top, Theme.Px(110), Theme.Px(32));
            AcceptButton = save;
            CancelButton = cancel;
            Controls.AddRange(new Control[] { preview, ownPicture, frame, problem, cancel, save });
            ShowPreview();
        }

        /// <summary>A built-in icon. It does not count while <see cref="Picture"/> is set.</summary>
        public string ChosenIcon { get; private set; }

        /// <summary>The user's own picture at key size, or null.</summary>
        public Bitmap Picture { get; private set; }

        /// <summary>Whether the picture was opened just now, so that it still has to be stored.</summary>
        public bool IsNewPicture { get; private set; }

        /// <summary>Null when the text is simply the profile's name, so that it follows a later rename.</summary>
        public string ChosenText
        {
            get
            {
                string clean = Profile.CleanName(text.Text);
                return clean == profile.Name ? null : clean;
            }
        }

        private void AddLabel(string caption, int x, int y, int width)
        {
            Label label = new Label { Text = caption, ForeColor = Theme.Muted, Font = Theme.Small, TextAlign = ContentAlignment.MiddleLeft };
            label.SetBounds(x, y, width, Theme.Px(20));
            Controls.Add(label);
        }

        private void AddIcon(string icon, int x, int y, int size)
        {
            FlatButton button = new FlatButton("", false);
            using (Bitmap key = KeyArt.Draw(icon, null, profile.Settings, false, false))
            {
                button.Image = new Bitmap(key, size - Theme.Px(8), size - Theme.Px(8));
            }
            button.BackColor = Theme.Window;
            button.AccessibleName = icon;
            button.SetBounds(x, y, size, size);
            button.Click += delegate
            {
                ChosenIcon = icon;
                SetPicture(null);
                ShowHint();
            };
            tips.SetToolTip(button, icon);
            icons.Add(icon, button);
            Controls.Add(button);
        }

        private void OpenPicture()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Choose a picture";
                dialog.Filter = "Pictures (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    SetPicture(KeyPictures.Open(dialog.FileName));
                    ShowHint();
                }
                catch (ProfileFormatException refusal) { ShowProblem(refusal.Message); }
                catch (IOException refusal) { ShowProblem(refusal.Message); }
                catch (UnauthorizedAccessException refusal) { ShowProblem(refusal.Message); }
            }
        }

        private void SetPicture(Bitmap picture)
        {
            if (Picture != null) Picture.Dispose();
            Picture = picture;
            IsNewPicture = picture != null;
            ShowPreview();
        }

        private void ShowPreview()
        {
            Image old = preview.Image;
            preview.Image = KeyArt.Draw(ChosenIcon, Picture, profile.Settings, text.Text.Trim().Length > 0, false);
            if (old != null) old.Dispose();
            foreach (KeyValuePair<string, FlatButton> pair in icons) Mark(pair.Value, Picture == null && pair.Key == ChosenIcon);
            Mark(ownPicture, Picture != null);
        }

        private static void Mark(FlatButton button, bool chosen)
        {
            button.FlatAppearance.BorderColor = chosen ? Theme.Accent : Theme.Track;
            button.FlatAppearance.BorderSize = chosen ? 2 : 1;
        }

        /// <summary>Roughly what the Stream Deck app does with the text: centred, at the bottom, two lines at most.</summary>
        private void DrawText(object sender, PaintEventArgs e)
        {
            using (Pen edge = new Pen(Theme.Track)) e.Graphics.DrawRectangle(edge, 0, 0, preview.Width - 1, preview.Height - 1);
            string shown = Profile.CleanName(text.Text);
            if (shown.Length == 0) return;
            const TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak
                | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            Rectangle area = new Rectangle(Theme.Px(6), 0, preview.Width - Theme.Px(12), Theme.Px(42));
            int height = Math.Min(area.Height, TextRenderer.MeasureText(e.Graphics, shown, Theme.Strong, area.Size, flags).Height);
            area.Y = preview.Height - height - Theme.Px(8);
            area.Height = height;
            TextRenderer.DrawText(e.Graphics, shown, Theme.Strong, area, Color.White, flags);
        }

        private void ShowHint()
        {
            problem.ForeColor = Theme.Muted;
            problem.Text = "The GammaNut plugin shows this on your Stream Deck. An icon or title that you set in the Stream Deck app "
                + "comes first.";
        }

        private void ShowProblem(string message)
        {
            problem.ForeColor = Theme.Warning;
            problem.Text = message;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (preview.Image != null) preview.Image.Dispose();
                foreach (FlatButton button in icons.Values) button.Image.Dispose();
                if (Picture != null) Picture.Dispose();
                tips.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
