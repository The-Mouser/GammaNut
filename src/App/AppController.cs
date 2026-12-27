using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using GammaNut.App.Controls;
using GammaNut.Core;
using Microsoft.Win32;

namespace GammaNut.App
{
    /// <summary>
    /// Runs the app: owns the profiles, the driver, the hotkeys, the tray icon and the window. The window is
    /// only a view. Everything it does goes through this class.
    /// </summary>
    internal sealed class AppController : ApplicationContext
    {
        private const int SaveDelayMs = 500;
        private const int MaxSaveDelayMs = 600000;
        private const int RepairIntervalMs = 2000;

        private const int GuardMs = 30000;

        private readonly ProfileStore store = new ProfileStore(Path.Combine(Program.DataFolder, "settings.txt"));
        private readonly AppState state;
        private readonly IDisplayDriver driver;
        private readonly ProfileSwitcher switcher;
        private readonly HotkeyWindow hotkeys;
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly Control uiThread = new Control();
        private readonly Timer saveTimer = new Timer { Interval = SaveDelayMs };
        private readonly Timer repairTimer = new Timer { Interval = RepairIntervalMs };
        private readonly Timer guardTimer = new Timer { Interval = GuardMs };
        private readonly StartGuard guard;
        private readonly UpdateGate gate;
        private readonly List<string> refusedHotkeys = new List<string>();
        private readonly KeyPictures pictures = new KeyPictures(Path.Combine(Program.DataFolder, "pictures"));
        private readonly PluginServer plugin;
        private MainForm window;
        private SwitchNotice notice;
        private ApplyProblems lastProblems;
        private bool notConnected;
        private bool switched = true;
        private bool announce;
        private bool exiting;

        /// <param name="driver">Already checked: GammaNut does not get this far without an NVIDIA card.</param>
        /// <param name="guard">Already watching, because the driver has been used.</param>
        public AppController(int showMessage, bool startHidden, IDisplayDriver driver, StartGuard guard)
        {
            this.driver = driver;
            this.guard = guard;
            state = store.Load();
            switcher = new ProfileSwitcher(driver, state);
            uiThread.CreateControl();
            IntPtr ignored = uiThread.Handle;

            hotkeys = new HotkeyWindow(showMessage);
            hotkeys.ShowRequested += delegate { ShowWindow(); };

            gate = new UpdateGate(BringUpToDate, ApplyAfterSettling);
            saveTimer.Tick += delegate { SaveNow(); };
            repairTimer.Tick += delegate { if (gate.IsOpen && switcher.RepairIfChanged() > 0) gate.Request(); };
            guardTimer.Tick += delegate { guardTimer.Stop(); guard.Survived(); };
            guardTimer.Start();

            DarkMenu.Apply(menu);
            tray.Icon = LoadIcon(SystemInformation.SmallIconSize);
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowWindow(); };
            tray.Visible = true;

            SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
            SystemEvents.PowerModeChanged += OnPowerChanged;
            SystemEvents.SessionSwitch += OnSessionSwitch;
            SystemEvents.SessionEnding += OnSessionEnding;

            LeftOffAfterCrash = guard.LastRunBroke && state.ApplyAtStart && state.ActiveSlot != 0;
            if (guard.LastRunBroke || !state.ApplyAtStart)
            {
                state.Current = new Layout();
                state.Previous = new Layout();
                // Saved as well, or the start after this one would bring the profile back.
                SaveSoon();
            }
            plugin = new PluginServer(DescribeForPlugin, RunPluginCommand);
            RegisterHotkeys();
            ApplyAfterSettling();
            if (!startHidden || state.Configured.Count == 0 || LeftOffAfterCrash) ShowWindow();
            if (store.DamagedCopy != null)
            {
                Tell("Your settings file could not be read, so GammaNut started fresh. The old file was kept as "
                    + store.DamagedCopy);
            }
        }

        public AppState State
        {
            get { return state; }
        }

        public IList<DisplayInfo> Displays
        {
            get { return driver.GetDisplays(); }
        }

        /// <summary>What went wrong the last time settings were applied.</summary>
        public ApplyProblems Problems
        {
            get { return notConnected ? ApplyProblems.NoDisplay : lastProblems; }
        }

        /// <summary>Monitors on other graphics, such as the one built into the processor. GammaNut leaves them alone.</summary>
        public IList<DisplayInfo> OtherDisplays
        {
            get { return driver.GetOtherDisplays(); }
        }

        /// <summary>Changes are held back until Windows and the monitors are ready.</summary>
        public bool IsWaiting
        {
            get { return !gate.IsOpen; }
        }

        /// <summary>The last run ended abruptly just after it changed colors, so its profile was left off.</summary>
        public bool LeftOffAfterCrash { get; private set; }

        /// <summary>Why profiles cannot be read or saved, or null.</summary>
        public string StorageProblem
        {
            get { return store.Problem; }
        }

        /// <summary>Hotkeys that another program already owns, for the window to mention.</summary>
        public IList<string> RefusedHotkeys
        {
            get { return refusedHotkeys; }
        }

        public static Icon LoadIcon(Size size)
        {
            using (Stream stream = typeof(AppController).Assembly.GetManifestResourceStream("GammaNut.ico"))
            {
                return new Icon(stream, size);
            }
        }

        // Switching. The state changes at once. The driver, the window and the tray follow through the gate.

        public void Activate(int slot)
        {
            gate.UserIsHere();
            Switch(delegate { return switcher.Activate(slot); });
        }

        public void ApplyDefaults()
        {
            gate.UserIsHere();
            Switch(switcher.ApplyDefaults);
        }

        private void SwitchByHotkey(Func<bool> change)
        {
            announce = true;
            Switch(change);
        }

        private void Switch(Func<bool> change)
        {
            LeftOffAfterCrash = false;
            switched = true;
            notConnected = !change();
            SaveSoon();
            gate.Request();
        }

        /// <summary>Brings the monitors, the window, the tray and the stream deck in line with the state.</summary>
        private void BringUpToDate()
        {
            bool open = gate.IsOpen;
            if (open && switcher.HasWork)
            {
                // Looks at the monitors afresh, since HDR or its white level may have changed since the last switch.
                if (switched) driver.ForgetDisplays();
                if (guard.Watch(state.OnScreen))
                {
                    guardTimer.Stop();
                    guardTimer.Start();
                }
                lastProblems = switcher.Flush();
                repairTimer.Enabled = state.KeepApplied;
            }
            RefreshWindow();
            if (switched)
            {
                switched = false;
                BuildMenu();
                plugin.Publish();
            }
            if (announce && open && state.ShowNameOnSwitch) ShowNotice();
            announce = false;
        }

        /// <summary>Stops everything that runs by itself, so that an error cannot repeat without the user.</summary>
        public void StopAfterError()
        {
            gate.Cancel();
            repairTimer.Stop();
        }

        private void ShowNotice()
        {
            if (WindowsSettings.IsFullScreenGameRunning) return;
            Profile active = state.Get(state.ActiveSlot);
            if (notice == null) notice = new SwitchNotice();
            notice.ShowOn(NoticeDisplay(active), notConnected ? "Monitor not connected"
                : active == null ? "NVIDIA defaults"
                : active.Preview != null ? active.Name + " (not applied)" : active.Name, true);
        }

        /// <summary>The main monitor when the profile covers it, or else the first one it does cover.</summary>
        private DisplayInfo NoticeDisplay(Profile active)
        {
            DisplayInfo best = null;
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                if (active != null && !active.Covers(display.Id)) continue;
                if (best == null || display.IsPrimary) best = display;
            }
            return best;
        }

        private string DescribeForPlugin()
        {
            return PluginProtocol.Describe(state, delegate(Profile profile)
            {
                return pictures.DrawKey(profile, state.ActiveSlot == (profile == null ? 0 : profile.Slot));
            });
        }

        private void RunPluginCommand(PluginCommand command, int slot)
        {
            if (command == PluginCommand.Back) SwitchByHotkey(switcher.SwitchBack);
            else if (command == PluginCommand.Next) SwitchByHotkey(switcher.ActivateNext);
            else if (slot == 0) SwitchByHotkey(switcher.ApplyDefaults);
            else if (state.Get(slot) != null) SwitchByHotkey(delegate { return switcher.Activate(slot); });
        }

        // Editing. The active profile is always the one being edited, so every change shows at once. Colors stay a
        // preview until they are applied. Until then each profile keeps its own, so two can be compared.

        public void AddProfile()
        {
            int slot = state.FirstFreeSlot;
            if (slot == 0) return;
            state.Put(new Profile { Slot = slot, Name = "Profile " + slot, Hotkey = state.SuggestHotkey(slot) });
            RegisterHotkeys();
            Activate(slot);
            // The window selects the new name next, so it cannot wait for the gate.
            RefreshWindow();
        }

        public void DeleteActiveProfile()
        {
            gate.UserIsHere();
            string icon = state.Get(state.ActiveSlot).KeyIcon;
            Switch(delegate { switcher.Delete(state.ActiveSlot); return true; });
            DeleteUnusedPicture(icon);
            RegisterHotkeys();
        }

        public void EditKey(IWin32Window owner)
        {
            Profile profile = state.Get(state.ActiveSlot);
            using (KeyForm form = new KeyForm(profile, pictures.Get(profile.KeyIcon)))
            {
                if (form.ShowDialog(owner) != DialogResult.OK) return;
                string old = profile.KeyIcon;
                try
                {
                    if (form.IsNewPicture) profile.KeyIcon = pictures.Store(form.Picture);
                    else if (form.Picture == null) profile.KeyIcon = form.ChosenIcon;
                }
                catch (IOException problem)
                {
                    Tell("The picture was not saved. " + problem.Message);
                }
                catch (UnauthorizedAccessException problem)
                {
                    Tell("The picture was not saved. " + problem.Message);
                }
                profile.KeyText = form.ChosenText;
                DeleteUnusedPicture(old);
            }
            SaveNow();
        }

        private void DeleteUnusedPicture(string icon)
        {
            if (!state.Configured.Exists(delegate(Profile p) { return p.KeyIcon == icon; })) pictures.Delete(icon);
        }

        public void Preview(ColorSettings settings)
        {
            gate.UserIsHere();
            notConnected = !switcher.Preview(settings);
            gate.Request();
        }

        public void ApplyPreview()
        {
            state.Get(state.ActiveSlot).ApplyPreview();
            SaveNow();
            RefreshWindow();
        }

        public void CancelPreview()
        {
            gate.UserIsHere();
            switcher.DropPreview(state.ActiveSlot);
            gate.Request();
        }

        /// <summary>Offers to apply what is still a preview. Returns false when the user wants to stay.</summary>
        private bool AskAboutPreviews()
        {
            List<Profile> open = state.Configured.FindAll(delegate(Profile p) { return p.Preview != null; });
            if (open.Count == 0) return true;
            string names = string.Join(", ", open.ConvertAll(delegate(Profile p) { return "\"" + p.Name + "\""; }));
            DialogResult answer = MessageBox.Show("Apply your color changes to " + names + "?", "GammaNut",
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (answer == DialogResult.Cancel) return false;
            foreach (Profile profile in open)
            {
                if (answer == DialogResult.Yes) profile.ApplyPreview();
                else switcher.DropPreview(profile.Slot);
            }
            SaveSoon();
            gate.Request();
            return true;
        }

        public void Rename(string name)
        {
            Profile profile = state.Get(state.ActiveSlot);
            name = Profile.CleanName(name);
            if (profile == null || name.Length == 0) return;
            profile.Name = name;
            SaveSoon();
            BuildMenu();
        }

        public void MoveToDisplays(IList<string> displayIds)
        {
            gate.UserIsHere();
            Switch(delegate { return switcher.MoveToDisplays(state.ActiveSlot, displayIds); });
        }

        // Hotkeys.

        /// <summary>Stops the global hotkeys while the user is pressing a new one.</summary>
        public void PauseHotkeys()
        {
            hotkeys.UnregisterAll();
        }

        /// <summary>Returns null when the combination can be used, or a short reason why not.</summary>
        public string CheckHotkey(Hotkey hotkey, Hotkey current, int ownSlot)
        {
            if (hotkey.IsEmpty || hotkey.Equals(current)) return null;
            string owner = state.DescribeOwner(hotkey, ownSlot);
            if (owner != null) return hotkey + " is used by " + owner;
            return hotkeys.IsAvailable(hotkey) ? null : hotkey + " belongs to another program";
        }

        public void RegisterHotkeys()
        {
            hotkeys.UnregisterAll();
            refusedHotkeys.Clear();
            foreach (Profile profile in state.Configured)
            {
                int slot = profile.Slot;
                Register(profile.Hotkey, delegate { return switcher.Activate(slot); });
            }
            Register(state.SwitchBackHotkey, switcher.SwitchBack);
            Register(state.NextHotkey, switcher.ActivateNext);
            Register(state.DefaultsHotkey, switcher.ApplyDefaults);
            BuildMenu();
        }

        private void Register(Hotkey hotkey, Func<bool> change)
        {
            if (hotkey.IsEmpty) return;
            if (!hotkeys.Register(hotkey, delegate { SwitchByHotkey(change); })) refusedHotkeys.Add(hotkey.ToString());
        }

        // Sharing.

        public void Import(IWin32Window owner)
        {
            if (state.FreeSlots == 0)
            {
                Tell("All ten profiles are in use. Delete one first, then import.");
                return;
            }
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Import profiles";
                dialog.Filter = "GammaNut profiles (*.txt)|*.txt";
                if (dialog.ShowDialog(owner) != DialogResult.OK) return;
                try
                {
                    List<Profile> found = ProfileShare.Import(ProfileStore.ReadFile(dialog.FileName));
                    using (PickProfilesForm pick = PickProfilesForm.ForImport(found, state.FreeSlots))
                    {
                        if (pick.ShowDialog(owner) != DialogResult.OK) return;
                        state.AddToFreeSlots(pick.Picked);
                    }
                }
                catch (ProfileFormatException problem)
                {
                    Tell("Nothing was imported. " + problem.Message);
                    return;
                }
                catch (IOException problem)
                {
                    Tell("Nothing was imported. " + problem.Message);
                    return;
                }
                catch (UnauthorizedAccessException problem)
                {
                    Tell("Nothing was imported. " + problem.Message);
                    return;
                }
            }
            RegisterHotkeys();
            SaveSoon();
            RefreshWindow();
        }

        public void Export(IWin32Window owner)
        {
            using (PickProfilesForm pick = PickProfilesForm.ForExport(state.Configured))
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                if (pick.ShowDialog(owner) != DialogResult.OK) return;
                dialog.Title = "Export profiles";
                dialog.Filter = "GammaNut profiles (*.txt)|*.txt";
                dialog.DefaultExt = "txt";
                dialog.FileName = "GammaNut profiles.txt";
                if (dialog.ShowDialog(owner) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dialog.FileName, ProfileShare.Export(pick.Picked), new System.Text.UTF8Encoding(true));
                }
                catch (IOException problem)
                {
                    Tell("The file was not saved. " + problem.Message);
                }
                catch (UnauthorizedAccessException problem)
                {
                    Tell("The file was not saved. " + problem.Message);
                }
            }
        }

        // Options.

        public void ShowOptions(IWin32Window owner)
        {
            PauseHotkeys();
            using (OptionsForm options = new OptionsForm(this)) options.ShowDialog(owner);
            RegisterHotkeys();
            repairTimer.Enabled = state.KeepApplied;
            SaveSoon();
            RefreshWindow();
        }

        public void ShowAbout(IWin32Window owner)
        {
            using (AboutForm about = new AboutForm()) about.ShowDialog(owner);
        }

        public string DescribeSystem()
        {
            return "GammaNut " + Application.ProductVersion + Environment.NewLine
                + "Windows: " + Environment.OSVersion.Version + Environment.NewLine
                + "Full curve range allowed: " + (WindowsSettings.FullRangeAllowed ? "yes" : "no") + Environment.NewLine
                + "Last result: " + Problems + Environment.NewLine
                + driver.Describe();
        }

        public static void Tell(string message)
        {
            MessageBox.Show(message, "GammaNut", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // Window, tray and lifetime.

        public void ShowWindow()
        {
            if (window == null)
            {
                window = new MainForm(this);
                window.FormClosing += delegate(object sender, FormClosingEventArgs e)
                {
                    if (exiting || e.CloseReason == CloseReason.WindowsShutDown) return;
                    if (e.CloseReason != CloseReason.UserClosing)
                    {
                        // The Task Manager wants the whole app to end, not just this window.
                        Exit();
                        return;
                    }
                    bool leave = AskAboutPreviews();
                    e.Cancel = !leave || state.OnClose != WindowAction.Exit;
                    if (leave) Leave(state.OnClose);
                };
                window.Resize += delegate
                {
                    if (window.WindowState != FormWindowState.Minimized) return;
                    // Going to the tray keeps previews, so they can be judged on the whole screen.
                    if (state.OnMinimize != WindowAction.Exit || AskAboutPreviews()) Leave(state.OnMinimize);
                    else window.WindowState = FormWindowState.Normal;
                };
            }
            driver.ForgetDisplays();
            window.ShowState();
            window.Show();
            if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
            window.Activate();
        }

        /// <summary>Carries out what the user chose for the minimize or close button.</summary>
        private void Leave(WindowAction action)
        {
            if (action == WindowAction.Exit) Exit();
            if (action != WindowAction.Tray) return;
            window.Hide();
            if (state.TrayExplained) return;
            state.TrayExplained = true;
            SaveSoon();
            tray.ShowBalloonTip(6000, "GammaNut is still running",
                "Your hotkeys keep working. Click this icon to open the window, or right-click it to exit.", ToolTipIcon.None);
        }

        private void Exit()
        {
            exiting = true;
            ExitThread();
        }

        private void RefreshWindow()
        {
            if (window != null) window.ShowState();
        }

        private void BuildMenu()
        {
            menu.Items.Clear();
            foreach (Profile profile in state.Configured)
            {
                int slot = profile.Slot;
                AddMenuItem(profile.Name, profile.Hotkey, state.ActiveSlot == slot, delegate { Activate(slot); });
            }
            AddMenuItem("NVIDIA defaults", state.DefaultsHotkey, state.ActiveSlot == 0, delegate { ApplyDefaults(); });
            menu.Items.Add(new ToolStripSeparator());
            AddMenuItem("Open GammaNut", Hotkey.None, false, delegate { ShowWindow(); });
            AddMenuItem("About GammaNut", Hotkey.None, false, delegate { ShowAbout(null); });
            AddMenuItem("Exit", Hotkey.None, false, delegate { if (AskAboutPreviews()) Exit(); });

            Profile active = state.Get(state.ActiveSlot);
            tray.Text = "GammaNut: " + (active == null ? "NVIDIA defaults" : active.Name);
        }

        private void AddMenuItem(string text, Hotkey hotkey, bool isChecked, EventHandler click)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text.Replace("&", "&&"), null, click);
            item.ForeColor = Theme.Text;
            item.Checked = isChecked;
            item.ShortcutKeyDisplayString = hotkey.ToString();
            menu.Items.Add(item);
        }

        public void SaveSoon()
        {
            saveTimer.Stop();
            saveTimer.Interval = SaveDelayMs;
            saveTimer.Start();
        }

        private void SaveNow()
        {
            saveTimer.Stop();
            string before = store.Problem;
            if (!store.Save(state) && store.CanSave)
            {
                // Another program may hold the file for a moment. Each attempt waits longer than the last.
                saveTimer.Interval = Math.Min(saveTimer.Interval * 4, MaxSaveDelayMs);
                saveTimer.Start();
            }
            if (store.Problem != before) RefreshWindow();
            // The plugin hears about edits at the same calm pace, not on every step of a drag.
            plugin.Publish();
        }

        // Windows wipes the curve on these events. They may arrive on another thread.

        private void OnDisplayChanged(object sender, EventArgs e)
        {
            RunOnUiThread(delegate { driver.ForgetDisplays(); gate.Settle(); });
        }

        private void OnPowerChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend) RunOnUiThread(delegate { gate.Leave(Away.Asleep); });
            if (e.Mode == PowerModes.Resume) RunOnUiThread(delegate { gate.Return(Away.Asleep); });
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            switch (e.Reason)
            {
                case SessionSwitchReason.SessionLock: RunOnUiThread(delegate { gate.Leave(Away.Locked); }); break;
                case SessionSwitchReason.ConsoleDisconnect: RunOnUiThread(delegate { gate.Leave(Away.Disconnected); }); break;
                case SessionSwitchReason.ConsoleConnect: RunOnUiThread(delegate { gate.Return(Away.Disconnected); }); break;
                // Nobody can unlock a PC that sleeps or a session that is not on show.
                case SessionSwitchReason.SessionUnlock: RunOnUiThread(delegate { gate.Return(Away.Locked | Away.Asleep | Away.Disconnected); }); break;
            }
        }

        private void OnSessionEnding(object sender, SessionEndingEventArgs e)
        {
            guard.End();
        }

        private void RunOnUiThread(MethodInvoker action)
        {
            if (uiThread.InvokeRequired) uiThread.BeginInvoke(action);
            else if (uiThread.IsHandleCreated) action();
        }

        private void ApplyAfterSettling()
        {
            driver.ForgetDisplays();
            switcher.Reapply();
            gate.Request();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
                SystemEvents.PowerModeChanged -= OnPowerChanged;
                SystemEvents.SessionSwitch -= OnSessionSwitch;
                SystemEvents.SessionEnding -= OnSessionEnding;
                if (saveTimer.Enabled) SaveNow();
                tray.Visible = false;
                tray.Dispose();
                hotkeys.Dispose();
                plugin.Dispose();
                pictures.Dispose();
                gate.Dispose();
                saveTimer.Dispose();
                repairTimer.Dispose();
                guardTimer.Dispose();
                guard.End();
                menu.Dispose();
                if (notice != null) notice.Dispose();
                if (window != null) window.Dispose();
                uiThread.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
