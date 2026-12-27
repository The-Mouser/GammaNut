using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using GammaNut.App.Controls;
using GammaNut.Core;

namespace GammaNut.App
{
    /// <summary>Shows exactly what a file holds, or will hold, and lets the user choose from it.</summary>
    internal sealed class PickProfilesForm : Form
    {
        private readonly List<Profile> profiles;
        private readonly CheckedListBox list = new CheckedListBox();
        private readonly Label problem = new Label();
        private readonly FlatButton accept;
        private readonly int limit;

        private PickProfilesForm(string title, string explanation, string action, List<Profile> profiles, int limit)
        {
            this.profiles = profiles;
            this.limit = limit;
            Theme.Prepare(this);
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = Theme.Px(560, 420);
            int pad = Theme.Px(20);
            int width = ClientSize.Width - 2 * pad;

            Label text = new Label { Text = explanation, ForeColor = Theme.Muted };
            text.SetBounds(pad, pad, width, Theme.Px(44));

            list.BackColor = Theme.Field;
            list.ForeColor = Theme.Text;
            list.BorderStyle = BorderStyle.FixedSingle;
            list.CheckOnClick = true;
            list.IntegralHeight = false;
            list.HorizontalScrollbar = true;
            list.SetBounds(pad, Theme.Px(72), width, Theme.Px(250));
            for (int i = 0; i < profiles.Count; i++) list.Items.Add(Describe(profiles[i]), i < limit);
            list.ItemCheck += delegate { BeginInvoke(new MethodInvoker(Check)); };

            problem.ForeColor = Theme.Warning;
            problem.SetBounds(pad, Theme.Px(330), width, Theme.Px(22));

            accept = new FlatButton(action, true) { DialogResult = DialogResult.OK };
            accept.SetBounds(ClientSize.Width - pad - Theme.Px(110), Theme.Px(368), Theme.Px(110), Theme.Px(32));
            FlatButton cancel = new FlatButton("Cancel", false) { DialogResult = DialogResult.Cancel };
            cancel.SetBounds(accept.Left - Theme.Px(120), accept.Top, Theme.Px(110), Theme.Px(32));
            AcceptButton = accept;
            CancelButton = cancel;
            Controls.AddRange(new Control[] { text, list, problem, accept, cancel });
        }

        public static PickProfilesForm ForImport(List<Profile> profiles, int freeSlots)
        {
            return new PickProfilesForm("Import profiles",
                "Choose what to add. Your own profiles stay as they are, and nothing changes on screen until you "
                + "switch to a new one.", "Import", profiles, freeSlots);
        }

        public static PickProfilesForm ForExport(List<Profile> profiles)
        {
            return new PickProfilesForm("Export profiles",
                "Choose what to share. The text file holds only the names and numbers below, not your hotkeys or "
                + "monitor details.", "Export", profiles, ProfileStore.SlotCount);
        }

        public List<Profile> Picked
        {
            get
            {
                List<Profile> picked = new List<Profile>();
                foreach (int index in list.CheckedIndices) picked.Add(profiles[index]);
                return picked;
            }
        }

        private void Check()
        {
            int count = list.CheckedIndices.Count;
            problem.Text = count > limit ? "Only " + limit + " of your ten profiles are free. Untick " + (count - limit) + "." : "";
            accept.Enabled = count > 0 && count <= limit;
        }

        private static string Describe(Profile profile)
        {
            ColorSettings s = profile.Settings;
            return profile.Name + ":  brightness " + Channels(s.Red.Brightness, s.Green.Brightness, s.Blue.Brightness, 1, "0")
                + ", contrast " + Channels(s.Red.Contrast, s.Green.Contrast, s.Blue.Contrast, 1, "0")
                + ", gamma " + Channels(s.Red.GammaHundredths, s.Green.GammaHundredths, s.Blue.GammaHundredths, 100, "0.00")
                + ", vibrance " + s.Vibrance + ", hue " + s.Hue;
        }

        private static string Channels(int red, int green, int blue, int divisor, string format)
        {
            string r = ((decimal)red / divisor).ToString(format, CultureInfo.CurrentCulture);
            if (red == green && green == blue) return r;
            return r + "/" + ((decimal)green / divisor).ToString(format, CultureInfo.CurrentCulture)
                + "/" + ((decimal)blue / divisor).ToString(format, CultureInfo.CurrentCulture);
        }
    }
}
