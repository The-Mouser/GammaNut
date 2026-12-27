using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using GammaNut.App.Controls;
using GammaNut.Core;
using GammaNut.Driver;
using Microsoft.Win32;

namespace GammaNut.App
{
    /// <summary>
    /// Runs the app: owns the profiles, the driver, the hotkeys, the tray icon and the window. The window is
    /// only a view. Everything it does goes through this class.
    /// </summary>
    internal sealed class AppController : ApplicationContext
    {
        // Fast enough to look instant while dragging, slow enough not to flood the driver.
        private const int ApplyIntervalMs = 25;
        private const int SaveDelayMs = 500;
        private const int SettleDelayMs = 1500;
        private const int RepairIntervalMs = 2000;

        private readonly ProfileStore store = new ProfileStore(Path.Combine(Program.DataFolder, "settings.txt"));
        private readonly AppState state;
        private readonly NvidiaDisplayDriver driver = new NvidiaDisplayDriver();
        private readonly ProfileSwitcher switcher;
        private readonly HotkeyWindow hotkeys;
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly Control uiThread = new Control();
        private readonly Timer applyTimer = new Timer { Interval = ApplyIntervalMs };
        private readonly Timer saveTimer = new Timer { Interval = SaveDelayMs };
        private readonly Timer settleTimer = new Timer { Interval = SettleDelayMs };
        private readonly Timer repairTimer = new Timer { Interval = RepairIntervalMs };
        private readonly List<string> refusedHotkeys = new List<string>();
        private readonly PluginServer plugin;
        private MainForm window;
        private SwitchNotice notice;
        private bool applyPending;
        private volatile bool away;
        private bool exiting;

        public AppController(int showMessage, bool startHidden)
        {
            state = store.Load();
            switcher = new ProfileSwitcher(driver, state);
            uiThread.CreateControl();
            IntPtr ignored = uiThread.Handle;

            hotkeys = new HotkeyWindow(showMessage);
            hotkeys.ShowRequested += delegate { ShowWindow(); };

            applyTimer.Tick += delegate { ApplyEdit(); };
            saveTimer.Tick += delegate { SaveNow(); };
            settleTimer.Tick += delegate { ApplyAfterSettling(); };
            repairTimer.Tick += delegate { if (!away && !settleTimer.Enabled) switcher.RepairIfChanged(); };
            switcher.Changed += delegate { BuildMenu(); RefreshWindow(); SaveSoon(); };

            DarkMenu.Apply(menu);
            tray.Icon = LoadIcon(SystemInformation.SmallIconSize);
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowWindow(); };
            tray.Visible = true;

            SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
            SystemEvents.PowerModeChanged += OnPowerChanged;
            SystemEvents.SessionSwitch += OnSessionSwitch;

            RegisterHotkeys();
            repairTimer.Enabled = state.KeepApplied;
            RestoreLastProfile();
            BuildMenu();
            plugin = new PluginServer(delegate { return PluginProtocol.Describe(state); }, RunPluginCommand);
            if (!startHidden || state.Configured.Count == 0) ShowWindow();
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
        public ApplyProblems Problems { get; private set; }

        public bool HasNvidiaDriver
        {
            get { return driver.HasNvidiaDriver; }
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

        // Switching. These run from the window, the tray menu and the hotkeys alike.

        public void Activate(int slot)
        {
            driver.ForgetDisplays();
            Finish(switcher.Activate(slot));
        }

        public void ApplyDefaults()
        {
            Finish(switcher.ApplyDefaults());
        }

        private void Finish(ApplyProblems problems)
        {
            applyPending = false;
            Problems = problems;
            RefreshWindow();
        }

        private void SwitchByHotkey(Func<ApplyProblems> change)
        {
            away = false;
            // Looks at the monitors afresh, since HDR or its white level may have changed since the last switch.
            driver.ForgetDisplays();
            Finish(change());
            plugin.Publish();
            if (!state.ShowNameOnSwitch) return;
            Profile active = state.Get(state.ActiveSlot);
            if (notice == null) notice = new SwitchNotice();
            notice.ShowOn(NoticeDisplay(active), Problems == ApplyProblems.NoDisplay ? "Monitor not connected"
                : active == null ? "NVIDIA defaults" : active.Name, true);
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

        private void RunPluginCommand(PluginCommand command, int slot)
        {
            if (command == PluginCommand.Back) SwitchByHotkey(switcher.SwitchBack);
            else if (command == PluginCommand.Next) SwitchByHotkey(switcher.ActivateNext);
            else if (slot == 0) SwitchByHotkey(switcher.ApplyDefaults);
            else if (state.Get(slot) != null) SwitchByHotkey(delegate { return switcher.Activate(slot); });
        }

        // Editing. The active profile is always the one being edited, so every change shows at once.

        public void AddProfile()
        {
            int slot = state.FirstFreeSlot;
            if (slot == 0) return;
            state.Put(new Profile { Slot = slot, Name = "Profile " + slot, Hotkey = state.SuggestHotkey(slot) });
            RegisterHotkeys();
            Activate(slot);
        }

        public void DeleteActiveProfile()
        {
            switcher.Delete(state.ActiveSlot);
            RegisterHotkeys();
        }

        public void Edit(ColorSettings settings)
        {
            Profile profile = state.Get(state.ActiveSlot);
            if (profile == null) return;
            profile.Settings = settings;
            applyPending = true;
            // The first change applies now. Further ones within the interval collapse into the latest.
            if (!applyTimer.Enabled)
            {
                ApplyEdit();
                applyTimer.Start();
            }
            SaveSoon();
        }

        private void ApplyEdit()
        {
            if (!applyPending)
            {
                applyTimer.Stop();
                return;
            }
            Finish(switcher.Activate(state.ActiveSlot));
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
            Finish(switcher.MoveToDisplays(state.ActiveSlot, displayIds));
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

        private void Register(Hotkey hotkey, Func<ApplyProblems> change)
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
                    if (e.CloseReason != CloseReason.UserClosing || exiting) return;
                    e.Cancel = state.OnClose != WindowAction.Exit;
                    Leave(state.OnClose);
                };
                window.Resize += delegate
                {
                    if (window.WindowState == FormWindowState.Minimized) Leave(state.OnMinimize);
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
            AddMenuItem("Exit", Hotkey.None, false, delegate { Exit(); });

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

        private void RestoreLastProfile()
        {
            if (state.ApplyAtStart)
            {
                switcher.Reapply();
                return;
            }
            state.Current = new Layout();
            state.Previous = new Layout();
        }

        public void SaveSoon()
        {
            saveTimer.Stop();
            saveTimer.Start();
        }

        private void SaveNow()
        {
            saveTimer.Stop();
            store.Save(state);
            // The plugin hears about edits at the same calm pace, not on every step of a drag.
            plugin.Publish();
        }

        // Windows wipes the curve on these events. The delay lets the monitors settle first. The events may
        // arrive on another thread.

        private void OnDisplayChanged(object sender, EventArgs e)
        {
            Settle();
        }

        private void OnPowerChanged(object sender, PowerModeChangedEventArgs e)
        {
            // The driver is left alone while the PC goes to sleep and until its monitors are back.
            if (e.Mode == PowerModes.Suspend) away = true;
            if (e.Mode != PowerModes.Resume) return;
            away = false;
            Settle();
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.ConsoleDisconnect) away = true;
            if (e.Reason != SessionSwitchReason.SessionUnlock && e.Reason != SessionSwitchReason.ConsoleConnect) return;
            away = false;
            Settle();
        }

        private void ApplyAfterSettling()
        {
            settleTimer.Stop();
            if (away) return;
            driver.ForgetDisplays();
            switcher.Reapply();
            RefreshWindow();
        }

        private void Settle()
        {
            if (!uiThread.IsHandleCreated) return;
            uiThread.BeginInvoke(new MethodInvoker(delegate
            {
                settleTimer.Stop();
                settleTimer.Start();
            }));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
                SystemEvents.PowerModeChanged -= OnPowerChanged;
                SystemEvents.SessionSwitch -= OnSessionSwitch;
                if (saveTimer.Enabled) SaveNow();
                tray.Visible = false;
                tray.Dispose();
                hotkeys.Dispose();
                plugin.Dispose();
                applyTimer.Dispose();
                saveTimer.Dispose();
                settleTimer.Dispose();
                repairTimer.Dispose();
                menu.Dispose();
                if (notice != null) notice.Dispose();
                if (window != null) window.Dispose();
                uiThread.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
