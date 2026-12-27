using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace GammaNut.App
{
    [Flags]
    internal enum Away
    {
        No = 0,
        Asleep = 1,
        Locked = 2,
        Disconnected = 4
    }

    /// <summary>
    /// The only way to the display driver, whoever asks: sliders, hotkeys, the tray, the stream deck or a repair.
    /// Requests that come close together become one update. The gate shuts while the PC sleeps, is locked or is
    /// changing its monitors, because drivers are at their most fragile then.
    /// </summary>
    internal sealed class UpdateGate : IDisposable
    {
        // Close enough to look instant while dragging, and far enough apart not to flood the driver.
        private const int GapMs = 50;
        private const int SettleMs = 1500;

        private readonly Action update;
        private readonly Timer gap = new Timer { Interval = GapMs };
        private readonly Timer settle = new Timer();
        private readonly Stopwatch sinceUpdate = new Stopwatch();
        private bool updating;
        private int opensAt;
        private Away away;

        /// <param name="update">Does the work. It runs even while the gate is shut, so check <see cref="IsOpen"/>.</param>
        /// <param name="opened">Runs when the gate opens again.</param>
        public UpdateGate(Action update, Action opened)
        {
            this.update = update;
            gap.Tick += delegate { Run(); };
            settle.Tick += delegate
            {
                settle.Stop();
                if (IsOpen) opened();
            };
        }

        public bool IsOpen
        {
            get { return away == Away.No && !settle.Enabled; }
        }

        /// <summary>Asks for an update: now if the last one is long enough ago, or else as soon as it is.</summary>
        public void Request()
        {
            if (updating || (sinceUpdate.IsRunning && sinceUpdate.ElapsedMilliseconds < GapMs)) gap.Start();
            else Run();
        }

        private void Run()
        {
            gap.Stop();
            updating = true;
            try
            {
                update();
            }
            finally
            {
                updating = false;
                // Counted from the end, because one call into the driver can take longer than the gap.
                sinceUpdate.Restart();
            }
        }

        /// <summary>Drops a waiting request, after an error.</summary>
        public void Cancel()
        {
            gap.Stop();
        }

        public void Leave(Away reason)
        {
            away |= reason;
        }

        public void Return(Away reason)
        {
            away &= ~reason;
            if (away == Away.No) Settle();
        }

        /// <summary>Someone is using the window or the tray menu, so the PC is awake and unlocked, whatever Windows reported.</summary>
        public void UserIsHere()
        {
            if (away != Away.No) Return(away);
        }

        public void Settle()
        {
            Settle(SettleMs);
        }

        /// <summary>Shuts the gate for a while. It never shortens a longer wait that is already running.</summary>
        public void Settle(int milliseconds)
        {
            int left = settle.Enabled ? unchecked(opensAt - Environment.TickCount) : 0;
            int wait = Math.Max(milliseconds, left);
            opensAt = unchecked(Environment.TickCount + wait);
            settle.Stop();
            settle.Interval = wait;
            settle.Start();
        }

        public void Dispose()
        {
            gap.Dispose();
            settle.Dispose();
        }
    }
}
