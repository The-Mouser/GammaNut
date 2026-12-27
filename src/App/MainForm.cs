using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using GammaNut.App.Controls;
using GammaNut.Core;

namespace GammaNut.App
{
    /// <summary>
    /// The window: set-up profiles on the left, the active profile's settings on the right. There is no Apply
    /// or Save button. Every change goes to the screen and to disk by itself.
    /// </summary>
    internal sealed class MainForm : Form
    {
        private const int AllChannels = 0, RedChannel = 1, GreenChannel = 2, BlueChannel = 3;

        private readonly AppController controller;
        private readonly Panel sidebar = new Panel();
        private readonly Panel list = new Panel();
        private readonly Panel editor = new Panel();
        private readonly Panel welcome = new Panel();
        private readonly Label status = new Label();
        private readonly FlatButton unlock = new FlatButton("Allow strong curves...", false);
        private readonly FlatButton export = new FlatButton("Export...", false);
        private readonly FlatButton apply = new FlatButton("Apply", true);
        private readonly FlatButton cancel = new FlatButton("Cancel", false);
        private readonly TextBox name = new TextBox();
        private readonly HotkeyBox hotkey = new HotkeyBox("Hotkey");
        private readonly MonitorButton monitors = new MonitorButton("Apply to");
        private readonly ChoiceButton channel = new ChoiceButton("Color channel");
        private readonly SliderRow brightness = new SliderRow("Brightness", 0, 100, 50, false, "%");
        private readonly SliderRow contrast = new SliderRow("Contrast", 0, 100, 50, false, "%");
        private readonly SliderRow gamma = new SliderRow("Gamma",
            ChannelSettings.MinGamma, ChannelSettings.MaxGamma, ChannelSettings.DefaultGamma, true, "");
        private readonly SliderRow vibrance = new SliderRow("Digital vibrance", 0, 100, 50, false, "%");
        private readonly SliderRow hue = new SliderRow("Hue", 0, ColorSettings.MaxHue, 0, false, "\u00B0");
        private int shownSlot = -1;
        private bool loading;

        public MainForm(AppController controller)
        {
            this.controller = controller;
            Theme.Prepare(this);
            Text = "GammaNut";
            Icon = AppController.LoadIcon(SystemInformation.IconSize);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = Theme.Px(860, 600);
            BuildSidebar();
            BuildEditor();
            BuildWelcome();
        }

        private Profile Active
        {
            get { return controller.State.Get(controller.State.ActiveSlot); }
        }

        /// <summary>Brings everything on screen in line with the state. Safe to call at any time.</summary>
        public void ShowState()
        {
            loading = true;
            ShowList();
            Profile profile = Active;
            editor.Visible = profile != null;
            welcome.Visible = profile == null;
            if (profile != null) ShowProfile(profile);
            shownSlot = controller.State.ActiveSlot;
            export.Enabled = controller.State.Configured.Count > 0;
            ShowStatus();
            loading = false;
        }

        private void ShowList()
        {
            bool hadFocus = list.ContainsFocus;
            list.SuspendLayout();
            while (list.Controls.Count > 0) list.Controls[0].Dispose();

            AddItem("NVIDIA defaults", controller.State.DefaultsHotkey, 0, false);
            foreach (Profile profile in controller.State.Configured)
            {
                AddItem(profile.Name, profile.Hotkey, profile.Slot, profile.Preview != null);
            }
            if (controller.State.FreeSlots > 0)
            {
                FlatButton add = new FlatButton("+  Add profile", false);
                add.BackColor = Theme.Sidebar;
                add.FlatAppearance.BorderColor = Theme.Track;
                add.Click += delegate { BeginInvoke(new MethodInvoker(AddProfile)); };
                Place(add);
            }
            list.ResumeLayout();
            if (hadFocus) FocusActiveItem();
        }

        /// <summary>Takes the focus off a button that is about to go grey, or it would land on the next button.</summary>
        private void FocusActiveItem()
        {
            list.Controls[IndexOfActive()].Focus();
        }

        private int IndexOfActive()
        {
            List<Profile> profiles = controller.State.Configured;
            return 1 + profiles.FindIndex(delegate(Profile p) { return p.Slot == controller.State.ActiveSlot; });
        }

        private void AddItem(string text, Hotkey key, int slot, bool isPreview)
        {
            ProfileItem item = new ProfileItem(text, key.IsEmpty ? "No hotkey" : key.ToString(),
                controller.State.ActiveSlot == slot, isPreview);
            // Deferred, because the click rebuilds this list and would dispose the item in its own event.
            item.Click += delegate
            {
                BeginInvoke(new MethodInvoker(delegate
                {
                    if (slot == 0) controller.ApplyDefaults();
                    else controller.Activate(slot);
                }));
            };
            Place(item);
        }

        private void Place(Control control)
        {
            int count = list.Controls.Count;
            int top = count == 0 ? 0 : list.Controls[count - 1].Bottom + Theme.Px(2);
            control.SetBounds(0, top, list.ClientSize.Width, control.Height);
            list.Controls.Add(control);
        }

        private void AddProfile()
        {
            controller.AddProfile();
            name.Focus();
            name.SelectAll();
        }

        private void ShowProfile(Profile profile)
        {
            if (!name.Focused || shownSlot != profile.Slot) name.Text = profile.Name;
            hotkey.Hotkey = profile.Hotkey;

            monitors.Show(controller.Displays, profile);
            if (shownSlot != profile.Slot) channel.Select(AllChannels);
            ShowSliders(profile.Shown);
            apply.Enabled = cancel.Enabled = profile.Preview != null;
        }

        private void ShowSliders(ColorSettings s)
        {
            brightness.Value = ShownValue(s.Red.Brightness, s.Green.Brightness, s.Blue.Brightness);
            contrast.Value = ShownValue(s.Red.Contrast, s.Green.Contrast, s.Blue.Contrast);
            gamma.Value = ShownValue(s.Red.GammaHundredths, s.Green.GammaHundredths, s.Blue.GammaHundredths);
            vibrance.Value = s.Vibrance;
            hue.Value = s.Hue;
        }

        /// <summary>With all channels chosen, the slider sits at their average.</summary>
        private int ShownValue(int red, int green, int blue)
        {
            switch ((int)channel.Choice)
            {
                case RedChannel: return red;
                case GreenChannel: return green;
                case BlueChannel: return blue;
                default: return (int)Math.Round((red + green + blue) / 3.0);
            }
        }

        private void OnSliderEdited(object sender, EventArgs e)
        {
            Profile profile = Active;
            if (loading || profile == null) return;
            ColorSettings s = profile.Shown;
            controller.Preview(new ColorSettings(
                EditChannel(s.Red, RedChannel, sender),
                EditChannel(s.Green, GreenChannel, sender),
                EditChannel(s.Blue, BlueChannel, sender),
                vibrance.Value, hue.Value));
        }

        /// <summary>Changes only the setting that moved, so the other two keep any per-channel differences.</summary>
        private ChannelSettings EditChannel(ChannelSettings old, int which, object moved)
        {
            int chosen = (int)channel.Choice;
            if (chosen != AllChannels && chosen != which) return old;
            return new ChannelSettings(
                moved == brightness ? brightness.Value : old.Brightness,
                moved == contrast ? contrast.Value : old.Contrast,
                moved == gamma ? gamma.Value : old.GammaHundredths);
        }

        private void ShowStatus()
        {
            ApplyProblems problems = controller.Problems;
            string text = "";
            if (controller.StorageProblem != null) text = controller.StorageProblem;
            else if (controller.LeftOffAfterCrash)
                text = "GammaNut or Windows stopped suddenly last time, so your profile was left off. Pick it to use it again.";
            else if ((problems & ApplyProblems.NoDisplay) != 0) text = "That monitor is not connected.";
            else if (controller.IsWaiting) text = "Waiting a moment for Windows and the monitors to get ready.";
            else if (controller.IsNvidiaMissing)
                text = "No NVIDIA driver was found. Brightness, contrast and gamma work, but vibrance and hue do not.";
            else if ((problems & ApplyProblems.CurveRefused) != 0)
                text = WindowsSettings.FullRangeAllowed
                    ? "Windows refused this curve. If you just allowed strong curves, restart Windows."
                    : "Windows refused this curve because it is very strong.";
            else if ((problems & ApplyProblems.NotNvidia) != 0)
                text = "A monitor here is not connected to the NVIDIA card, so its vibrance and hue stay the same.";
            else if ((problems & (ApplyProblems.VibranceFailed | ApplyProblems.HueFailed)) != 0)
                text = "The NVIDIA driver did not accept the vibrance or hue setting.";
            else if (controller.RefusedHotkeys.Count > 0)
                text = "Another program already uses " + string.Join(", ", controller.RefusedHotkeys) + ".";
            // Not problems, just good to know. The second is the one NVIDIA setting that blocks these controls in HDR.
            bool hint = text.Length == 0;
            if (hint && Active != null && Active.Preview != null) text = "This is a preview. Apply keeps it, and Cancel goes back.";
            else if (hint && ShowsOnHdr())
                text = "HDR is on. If nothing changes, turn off \"Override to reference mode\" in the NVIDIA Control Panel.";
            status.ForeColor = hint ? Theme.Muted : Theme.Warning;
            status.Text = text;
            unlock.Visible = (problems & ApplyProblems.CurveRefused) != 0 && !WindowsSettings.FullRangeAllowed;
        }

        private bool ShowsOnHdr()
        {
            foreach (DisplayInfo info in controller.Displays)
            {
                if (info.IsHdr && Active != null && Active.Covers(info.Id)) return true;
            }
            return false;
        }

        private void BuildSidebar()
        {
            int width = Theme.Px(230);
            int pad = Theme.Px(12);
            sidebar.BackColor = Theme.Sidebar;
            sidebar.SetBounds(0, 0, width, ClientSize.Height);

            Label heading = NewLabel("PROFILES", Theme.Muted, Theme.Small);
            heading.SetBounds(pad + Theme.Px(2), Theme.Px(12), width - 2 * pad, Theme.Px(20));

            int half = (width - 2 * pad - Theme.Px(8)) / 2;
            int bottom = ClientSize.Height - pad - Theme.Px(32);
            FlatButton options = new FlatButton("Options...", false);
            options.SetBounds(pad, bottom, width - 2 * pad, Theme.Px(32));
            options.Click += delegate { controller.ShowOptions(this); };
            FlatButton import = new FlatButton("Import...", false);
            import.SetBounds(pad, options.Top - Theme.Px(40), half, Theme.Px(32));
            import.Click += delegate { controller.Import(this); };
            export.SetBounds(import.Right + Theme.Px(8), import.Top, half, Theme.Px(32));
            export.Click += delegate { controller.Export(this); };

            list.BackColor = Theme.Sidebar;
            list.SetBounds(pad, Theme.Px(38), width - 2 * pad, import.Top - Theme.Px(48));

            sidebar.Controls.AddRange(new Control[] { heading, list, import, export, options });
            Controls.Add(sidebar);
        }

        private void BuildEditor()
        {
            int pad = Theme.Px(28);
            Rectangle area = new Rectangle(sidebar.Width, 0, ClientSize.Width - sidebar.Width, ClientSize.Height);
            int width = area.Width - 2 * pad;
            int column = (width - Theme.Px(20)) / 2;
            int second = pad + column + Theme.Px(20);
            editor.Bounds = new Rectangle(area.X, 0, area.Width, area.Height - Theme.Px(56));

            Label title = NewLabel("Color settings", Theme.Text, Theme.Title);
            title.SetBounds(pad, Theme.Px(18), Theme.Px(260), Theme.Px(32));
            FlatButton key = new FlatButton("Stream Deck key...", false);
            key.SetBounds(pad + width - Theme.Px(150), Theme.Px(18), Theme.Px(150), Theme.Px(32));
            key.Click += delegate { controller.EditKey(this); };

            Panel nameFrame = new Panel { BackColor = Theme.Field };
            name.BorderStyle = BorderStyle.None;
            name.BackColor = Theme.Field;
            name.ForeColor = Theme.Text;
            name.Font = Theme.Body;
            name.MaxLength = Profile.MaxNameLength;
            name.AccessibleName = "Profile name";
            nameFrame.Controls.Add(name);
            nameFrame.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(name.Focused ? Theme.Accent : Theme.Border))
                    e.Graphics.DrawRectangle(pen, 0, 0, nameFrame.Width - 1, nameFrame.Height - 1);
            };
            nameFrame.Click += delegate { name.Focus(); };
            name.GotFocus += delegate { nameFrame.Invalidate(); };
            name.LostFocus += delegate
            {
                nameFrame.Invalidate();
                if (Active != null) name.Text = Active.Name;
            };
            name.TextChanged += delegate
            {
                if (loading || !name.Focused) return;
                controller.Rename(name.Text);
                ShowList();
            };

            AddField("Name", nameFrame, pad, Theme.Px(62), column);
            AddField("Hotkey", hotkey, second, Theme.Px(62), column);
            AddField("Apply to", monitors, pad, Theme.Px(128), column);
            AddField("Color channel", channel, second, Theme.Px(128), column);
            name.SetBounds(Theme.Px(8), (nameFrame.Height - name.PreferredHeight) / 2, column - Theme.Px(16), name.PreferredHeight);

            hotkey.GotFocus += delegate { controller.PauseHotkeys(); };
            hotkey.LostFocus += delegate { controller.RegisterHotkeys(); ShowStatus(); };
            hotkey.Offered = delegate(Hotkey pressed)
            {
                Profile profile = Active;
                string refusal = controller.CheckHotkey(pressed, profile.Hotkey, profile.Slot);
                if (refusal != null) return refusal;
                profile.Hotkey = pressed;
                controller.SaveSoon();
                ShowList();
                return null;
            };

            monitors.Changed += delegate { controller.MoveToDisplays(monitors.Chosen); };
            channel.AddChoice("All channels", AllChannels);
            channel.AddChoice("Red", RedChannel);
            channel.AddChoice("Green", GreenChannel);
            channel.AddChoice("Blue", BlueChannel);
            channel.Select(AllChannels);
            channel.Chosen += delegate { ShowSliders(Active.Shown); };

            int top = Theme.Px(206);
            foreach (SliderRow row in new[] { brightness, contrast, gamma, vibrance, hue })
            {
                row.SetBounds(pad, top, width, Theme.Px(44));
                row.Edited += OnSliderEdited;
                editor.Controls.Add(row);
                top += Theme.Px(48);
            }

            int buttons = top + Theme.Px(14);
            apply.SetBounds(pad, buttons, Theme.Px(130), Theme.Px(32));
            apply.Click += delegate { FocusActiveItem(); controller.ApplyPreview(); };
            cancel.SetBounds(apply.Right + Theme.Px(8), buttons, Theme.Px(100), Theme.Px(32));
            cancel.Click += delegate { FocusActiveItem(); controller.CancelPreview(); };
            FlatButton delete = new FlatButton("Delete profile", false);
            delete.SetBounds(pad + width - Theme.Px(120), buttons, Theme.Px(120), Theme.Px(32));
            FlatButton restore = new FlatButton("Restore defaults", false);
            restore.SetBounds(delete.Left - Theme.Px(138), buttons, Theme.Px(130), Theme.Px(32));
            restore.Click += delegate { controller.Preview(ColorSettings.Default); };
            delete.Click += delegate
            {
                DialogResult answer = MessageBox.Show(this, "Delete the profile \"" + Active.Name + "\"?", "GammaNut",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                if (answer == DialogResult.Yes) controller.DeleteActiveProfile();
            };

            status.UseMnemonic = false;
            status.TextAlign = ContentAlignment.MiddleLeft;
            unlock.SetBounds(area.Right - pad - Theme.Px(170), area.Height - Theme.Px(48), Theme.Px(170), Theme.Px(32));
            status.SetBounds(area.X + pad, area.Height - Theme.Px(52), width - Theme.Px(180), Theme.Px(40));
            unlock.Click += delegate { Unlock(); };

            editor.Controls.AddRange(new Control[] { title, key, apply, cancel, restore, delete });
            Controls.Add(editor);
            Controls.Add(status);
            Controls.Add(unlock);
        }

        private void AddField(string caption, Control field, int x, int y, int width)
        {
            Label label = NewLabel(caption, Theme.Muted, Theme.Small);
            label.SetBounds(x, y, width, Theme.Px(20));
            field.SetBounds(x, y + Theme.Px(22), width, Theme.Px(32));
            editor.Controls.Add(label);
            editor.Controls.Add(field);
        }

        private void BuildWelcome()
        {
            welcome.Bounds = editor.Bounds;
            int pad = Theme.Px(28);
            int width = welcome.Width - 2 * pad;
            Label title = NewLabel("NVIDIA defaults are showing", Theme.Text, Theme.Title);
            title.SetBounds(pad, Theme.Px(18), width, Theme.Px(32));
            Label text = NewLabel(
                "Pick a profile on the left to use it and change it, or add a new one. Changes show at once, and Apply "
                + "keeps them.\n\n"
                + "A profile holds brightness, contrast, gamma, digital vibrance and hue. Give it a hotkey and you can "
                + "switch to it from any game or program. You can set up ten.", Theme.Muted, Theme.Body);
            text.TextAlign = ContentAlignment.TopLeft;
            text.SetBounds(pad, Theme.Px(62), width, Theme.Px(110));
            FlatButton add = new FlatButton("Add profile", true);
            add.SetBounds(pad, Theme.Px(182), Theme.Px(140), Theme.Px(36));
            add.Click += delegate { AddProfile(); };
            welcome.Controls.AddRange(new Control[] { title, text, add });
            Controls.Add(welcome);
        }

        private void Unlock()
        {
            DialogResult answer = MessageBox.Show(this,
                "Windows blocks very strong curves to protect against unreadable screens. GammaNut can turn that "
                + "limit off for this PC. Windows will ask for administrator permission, and you need to restart "
                + "Windows afterwards.\n\nTurn the limit off?",
                "GammaNut", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
            if (WindowsSettings.AllowFullRange()) AppController.Tell("Done. Restart Windows to finish.");
            ShowStatus();
        }

        private static Label NewLabel(string text, Color color, Font font)
        {
            return new Label { Text = text, ForeColor = color, Font = font, TextAlign = ContentAlignment.MiddleLeft };
        }
    }
}
