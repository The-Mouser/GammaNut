using System;
using System.Collections.Generic;
using System.Windows.Forms;
using GammaNut.Core;

namespace GammaNut.App.Controls
{
    /// <summary>
    /// Chooses one monitor, several or all. The list stays open while ticking, and each monitor shows its own
    /// number meanwhile, so nobody has to guess which is which.
    /// </summary>
    internal sealed class MonitorButton : FlatButton
    {
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly List<SwitchNotice> labels = new List<SwitchNotice>();
        private IList<DisplayInfo> displays = new DisplayInfo[0];
        private IList<DisplayInfo> others = new DisplayInfo[0];
        private List<string> chosen = new List<string>();

        public MonitorButton(string accessibleName) : base("", false)
        {
            AccessibleName = accessibleName;
            MakeChoice();
            DarkMenu.Apply(menu);
            menu.Closing += delegate(object sender, ToolStripDropDownClosingEventArgs e)
            {
                e.Cancel = e.CloseReason == ToolStripDropDownCloseReason.ItemClicked;
            };
            menu.Opened += delegate { LabelMonitors(); };
            menu.Closed += delegate { RemoveLabels(); };
        }

        public event EventHandler Changed;

        /// <summary>The chosen monitors. Empty means all of them.</summary>
        public IList<string> Chosen
        {
            get { return chosen.ToArray(); }
        }

        /// <param name="unavailable">Monitors that are not on the NVIDIA card. The list shows them, but greyed out.</param>
        public void Show(IList<DisplayInfo> connected, IList<DisplayInfo> unavailable, Profile profile)
        {
            displays = connected;
            others = unavailable;
            chosen = new List<string>(profile.DisplayIds);
            Text = Summary();
            if (!menu.Visible) return;
            foreach (ToolStripItem item in menu.Items) UpdateTick(item);
        }

        private string Summary()
        {
            if (chosen.Count == 0) return "All monitors";
            if (chosen.Count > 1) return chosen.Count + " monitors";
            foreach (DisplayInfo display in displays)
            {
                if (IsChosen(display.Id)) return Describe(display);
            }
            return "A monitor that is not connected";
        }

        private static string Describe(DisplayInfo display)
        {
            return display.Number + ": " + display.FriendlyName
                + (display.IsPrimary ? ", main" : "") + (display.IsHdr ? ", HDR" : "");
        }

        private bool IsChosen(string id)
        {
            return chosen.Exists(delegate(string other) { return string.Equals(id, other, StringComparison.OrdinalIgnoreCase); });
        }

        private void AddItem(string text, string id)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text.Replace("&", "&&")) { Tag = id, ForeColor = Theme.Text };
            item.Click += delegate { Toggle(id); };
            UpdateTick(item);
            menu.Items.Add(item);
        }

        private void UpdateTick(ToolStripItem item)
        {
            string id = item.Tag as string;
            if (id == null) return;
            ((ToolStripMenuItem)item).Checked = id.Length == 0 ? chosen.Count == 0 : IsChosen(id);
        }

        private void Toggle(string id)
        {
            if (id.Length == 0) chosen.Clear();
            else if (!IsChosen(id)) chosen.Add(id);
            else chosen.RemoveAll(delegate(string other) { return string.Equals(id, other, StringComparison.OrdinalIgnoreCase); });
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            while (menu.Items.Count > 0) menu.Items[0].Dispose();
            AddItem("All monitors", "");
            menu.Items.Add(new ToolStripSeparator());
            foreach (DisplayInfo display in displays) AddItem(Describe(display), display.Id);
            foreach (string id in chosen.ToArray())
            {
                bool connected = false;
                foreach (DisplayInfo display in displays) connected |= string.Equals(id, display.Id, StringComparison.OrdinalIgnoreCase);
                if (!connected) AddItem("A monitor that is not connected", id);
            }
            foreach (DisplayInfo display in others)
            {
                menu.Items.Add(new ToolStripMenuItem(Describe(display).Replace("&", "&&") + " (not on the NVIDIA card)") { Enabled = false });
            }
            menu.MinimumSize = new System.Drawing.Size(Width, 0);
            menu.Show(this, new System.Drawing.Point(0, Height));
        }

        private void LabelMonitors()
        {
            RemoveLabels();
            if (displays.Count < 2) return;
            foreach (DisplayInfo display in displays)
            {
                SwitchNotice label = new SwitchNotice();
                labels.Add(label);
                label.ShowOn(display, Describe(display), false);
            }
        }

        private void RemoveLabels()
        {
            foreach (SwitchNotice label in labels) label.Dispose();
            labels.Clear();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                RemoveLabels();
                menu.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
