using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using GammaNut.Core;

namespace GammaNut.App
{
    /// <summary>
    /// A hidden window that owns the global hotkeys. RegisterHotKey delivers a combination however it was
    /// produced, so a keyboard, a stream deck and a macro pad all work, and it needs no keyboard hook, which
    /// anti-cheat software and antivirus tools dislike.
    /// </summary>
    internal sealed class HotkeyWindow : NativeWindow, IDisposable
    {
        private const int WmHotkey = 0x0312;
        private const int NoRepeat = 0x4000;
        private const int TestId = 0x3FFF;

        private readonly Dictionary<int, Action> actions = new Dictionary<int, Action>();
        private readonly int showMessage;

        public HotkeyWindow(int showMessage)
        {
            this.showMessage = showMessage;
            // An ordinary window that is never shown. A message-only window would miss the broadcast below.
            CreateHandle(new CreateParams { Caption = "GammaNut hotkeys" });
        }

        /// <summary>A second copy of the app was started and asks this one to come forward.</summary>
        public event EventHandler ShowRequested;

        /// <summary>Returns false when another program already owns the combination.</summary>
        public bool Register(Hotkey hotkey, Action action)
        {
            int id = actions.Count + 1;
            if (!RegisterHotKey(Handle, id, (int)hotkey.Modifiers | NoRepeat, hotkey.KeyCode)) return false;
            actions.Add(id, action);
            return true;
        }

        public void UnregisterAll()
        {
            foreach (int id in actions.Keys) UnregisterHotKey(Handle, id);
            actions.Clear();
        }

        public bool IsAvailable(Hotkey hotkey)
        {
            if (!RegisterHotKey(Handle, TestId, (int)hotkey.Modifiers | NoRepeat, hotkey.KeyCode)) return false;
            UnregisterHotKey(Handle, TestId);
            return true;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmHotkey)
            {
                Action action;
                if (actions.TryGetValue(m.WParam.ToInt32(), out action)) action();
                return;
            }
            if (m.Msg == showMessage && ShowRequested != null) ShowRequested(this, EventArgs.Empty);
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            UnregisterAll();
            DestroyHandle();
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RegisterHotKey(IntPtr window, int id, int modifiers, int key);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnregisterHotKey(IntPtr window, int id);
    }
}
