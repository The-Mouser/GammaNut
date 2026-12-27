using System;
using System.Drawing;
using System.Windows.Forms;
using GammaNut.App.Controls;
using GammaNut.Core;

namespace GammaNut.App
{
    /// <summary>App-wide choices. Like the main window, each one takes effect as soon as it is changed.</summary>
    internal sealed class OptionsForm : Form
    {
        private readonly AppController controller;
        private int top = Theme.Px(20);

        public OptionsForm(AppController controller)
        {
            this.controller = controller;
            AppState state = controller.State;
            Theme.Prepare(this);
            Text = "GammaNut options";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = Theme.Px(500, 460);

            CheckBox startup = AddCheck("Start GammaNut when I sign in to Windows", WindowsSettings.StartsWithWindows);
            startup.CheckedChanged += delegate
            {
                if (startup.Checked && WindowsSettings.RunsFromTemporaryFolder)
                {
                    AppController.Tell("GammaNut is running from inside the zip. Extract it to a folder first.");
                    startup.Checked = false;
                    return;
                }
                WindowsSettings.StartsWithWindows = startup.Checked;
            };
            CheckBox restore = AddCheck("Use the last profile again when GammaNut starts", state.ApplyAtStart);
            restore.CheckedChanged += delegate { state.ApplyAtStart = restore.Checked; };
            CheckBox keep = AddCheck("Put the profile back if a game or another program changes it", state.KeepApplied);
            keep.CheckedChanged += delegate { state.KeepApplied = keep.Checked; };
            CheckBox announce = AddCheck("Show the profile's name when I press a hotkey", state.ShowNameOnSwitch);
            announce.CheckedChanged += delegate { state.ShowNameOnSwitch = announce.Checked; };

            top += Theme.Px(8);
            AddWindowAction("When I minimize the window", state.OnMinimize, true, delegate(WindowAction a) { state.OnMinimize = a; });
            AddWindowAction("When I close the window", state.OnClose, false, delegate(WindowAction a) { state.OnClose = a; });
            AddHotkey("Switch back to the previous profile", state.SwitchBackHotkey, delegate(Hotkey k) { state.SwitchBackHotkey = k; });
            AddHotkey("Next profile", state.NextHotkey, delegate(Hotkey k) { state.NextHotkey = k; });
            AddHotkey("NVIDIA defaults", state.DefaultsHotkey, delegate(Hotkey k) { state.DefaultsHotkey = k; });

            FlatButton copy = new FlatButton("Copy details for a bug report", false);
            copy.SetBounds(Theme.Px(20), ClientSize.Height - Theme.Px(52), Theme.Px(220), Theme.Px(32));
            copy.Click += delegate
            {
                Clipboard.SetText(controller.DescribeSystem());
                copy.Text = "Copied";
            };
            FlatButton close = new FlatButton("Close", true) { DialogResult = DialogResult.OK };
            close.SetBounds(ClientSize.Width - Theme.Px(130), copy.Top, Theme.Px(110), Theme.Px(32));
            CancelButton = close;
            FlatButton about = new FlatButton("About...", false);
            about.SetBounds(close.Left - Theme.Px(108), copy.Top, Theme.Px(100), Theme.Px(32));
            about.Click += delegate { controller.ShowAbout(this); };
            Controls.Add(copy);
            Controls.Add(about);
            Controls.Add(close);
        }

        private CheckBox AddCheck(string text, bool value)
        {
            CheckBox box = new CheckBox { Text = text, Checked = value, UseMnemonic = false };
            box.SetBounds(Theme.Px(20), top, ClientSize.Width - Theme.Px(40), Theme.Px(28));
            top += Theme.Px(34);
            Controls.Add(box);
            return box;
        }

        private void AddWindowAction(string text, WindowAction value, bool offerTaskbar, Action<WindowAction> store)
        {
            ChoiceButton choice = new ChoiceButton(text);
            choice.AddChoice("Send it to the system tray", WindowAction.Tray);
            if (offerTaskbar) choice.AddChoice("Keep it in the taskbar", WindowAction.Taskbar);
            choice.AddChoice("Exit GammaNut", WindowAction.Exit);
            choice.Select(value);
            choice.Chosen += delegate { store((WindowAction)choice.Choice); };
            AddRow(text, choice);
        }

        private void AddHotkey(string text, Hotkey value, Action<Hotkey> store)
        {
            HotkeyBox box = new HotkeyBox(text) { Hotkey = value };
            box.Offered = delegate(Hotkey pressed)
            {
                string refusal = controller.CheckHotkey(pressed, box.Hotkey, 0);
                if (refusal == null) store(pressed);
                return refusal;
            };
            AddRow(text, box);
        }

        private void AddRow(string text, Control field)
        {
            Label label = new Label { Text = text, TextAlign = ContentAlignment.MiddleLeft };
            label.SetBounds(Theme.Px(20), top, Theme.Px(230), Theme.Px(32));
            field.SetBounds(Theme.Px(250), top, ClientSize.Width - Theme.Px(270), Theme.Px(32));
            top += Theme.Px(42);
            Controls.Add(label);
            Controls.Add(field);
        }
    }
}
