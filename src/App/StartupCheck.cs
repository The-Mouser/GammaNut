using System;
using System.Windows.Forms;
using GammaNut.Core;
using GammaNut.Driver;

namespace GammaNut.App
{
    /// <summary>
    /// Runs before anything else: GammaNut works only with an NVIDIA card. Without one it says so and ends, and
    /// no display setting has been read or changed. When Windows starts the app, the check comes late and repeats,
    /// because the driver can still be starting then. If the last run ended in a crash, such a start also asks
    /// first, or a crash in the driver itself could come back at every sign-in.
    /// </summary>
    internal sealed class StartupCheck : ApplicationContext
    {
        private const int SignInDelayMs = 10000;
        private const int SignInAttempts = 6;

        private readonly Timer timer = new Timer { Interval = SignInDelayMs };
        private readonly HotkeyWindow window;
        private readonly StartGuard guard;
        private NvidiaDisplayDriver driver;
        private string problem;
        private int attempts;
        private bool startHidden;
        private bool asking;
        private bool declined;

        private StartupCheck(int showMessage, StartGuard guard)
        {
            this.guard = guard;
            startHidden = true;
            window = new HotkeyWindow(showMessage);
            window.ShowRequested += delegate
            {
                if (asking) return;
                // The user started GammaNut by hand in the meantime and expects its window now.
                startHidden = false;
                Check(true);
            };
            timer.Tick += delegate { Check(++attempts == SignInAttempts); };
            timer.Start();
        }

        /// <summary>Returns the driver, or null when GammaNut has to end.</summary>
        public static NvidiaDisplayDriver Run(int showMessage, StartGuard guard, ref bool startHidden)
        {
            NvidiaDisplayDriver driver;
            string problem;
            if (startHidden)
            {
                using (StartupCheck wait = new StartupCheck(showMessage, guard))
                {
                    Application.Run(wait);
                    if (wait.declined) return null;
                    driver = wait.driver;
                    problem = wait.problem;
                    startHidden = wait.startHidden;
                }
            }
            else driver = Open(guard, out problem);
            if (driver == null) Refuse(problem);
            return driver;
        }

        private static NvidiaDisplayDriver Open(StartGuard guard, out string problem)
        {
            // Without a driver nothing can go wrong, and a PC without an NVIDIA card gets no files.
            if (NvidiaDisplayDriver.IsInstalled) guard.BeginStart();
            NvidiaDisplayDriver driver = NvidiaDisplayDriver.TryOpen(out problem);
            if (driver == null) guard.CancelStart();
            return driver;
        }

        private void Check(bool isLast)
        {
            if (startHidden && attempts == 1 && guard.LastRunBroke && NvidiaDisplayDriver.IsInstalled && !AskToStart())
            {
                declined = true;
                ExitThread();
                return;
            }
            driver = Open(guard, out problem);
            if (driver != null || isLast || !NvidiaDisplayDriver.IsInstalled) ExitThread();
        }

        private bool AskToStart()
        {
            asking = true;
            timer.Stop();
            DialogResult answer = MessageBox.Show("GammaNut or Windows stopped suddenly the last time GammaNut was running, so it has "
                + "not touched the graphics driver yet.\n\nStart GammaNut now? Your last profile stays off until you pick it. If you "
                + "choose No, GammaNut closes and asks again the next time you sign in.", "GammaNut",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            timer.Start();
            asking = false;
            return answer == DialogResult.Yes;
        }

        private static void Refuse(string problem)
        {
            string text = "GammaNut only works with an NVIDIA graphics card, and it found none that is ready to use on this PC ("
                + problem + ").\n\nNothing was changed. If this PC has an NVIDIA card, install its latest driver from nvidia.com and "
                + "start GammaNut again.";
            if (!WindowsSettings.StartsWithWindows)
            {
                MessageBox.Show(text, "GammaNut", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            DialogResult answer = MessageBox.Show(text + "\n\nShould GammaNut stop starting with Windows?", "GammaNut",
                MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (answer == DialogResult.Yes) WindowsSettings.StartsWithWindows = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                window.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
