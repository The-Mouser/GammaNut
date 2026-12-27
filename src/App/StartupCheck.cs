using System;
using System.Windows.Forms;
using GammaNut.Driver;

namespace GammaNut.App
{
    /// <summary>
    /// Runs before anything else: GammaNut works only with an NVIDIA card. Without one it says so and ends, and
    /// no display setting has been read or changed. When Windows starts the app, the check comes late and repeats,
    /// because the driver can still be starting then.
    /// </summary>
    internal sealed class StartupCheck : ApplicationContext
    {
        private const int SignInDelayMs = 10000;
        private const int SignInAttempts = 6;

        private readonly Timer timer = new Timer { Interval = SignInDelayMs };
        private readonly HotkeyWindow window;
        private NvidiaDisplayDriver driver;
        private string problem;
        private int attempts;
        private bool startHidden;

        private StartupCheck(int showMessage)
        {
            startHidden = true;
            window = new HotkeyWindow(showMessage);
            window.ShowRequested += delegate
            {
                // The user started GammaNut by hand in the meantime and expects its window now.
                startHidden = false;
                Check(true);
            };
            timer.Tick += delegate { Check(++attempts == SignInAttempts); };
            timer.Start();
        }

        /// <summary>Returns the driver, or null when GammaNut has to end.</summary>
        public static NvidiaDisplayDriver Run(int showMessage, ref bool startHidden)
        {
            NvidiaDisplayDriver driver;
            string problem;
            if (startHidden)
            {
                using (StartupCheck wait = new StartupCheck(showMessage))
                {
                    Application.Run(wait);
                    driver = wait.driver;
                    problem = wait.problem;
                    startHidden = wait.startHidden;
                }
            }
            else driver = NvidiaDisplayDriver.TryOpen(out problem);
            if (driver == null) Refuse(problem);
            return driver;
        }

        private void Check(bool isLast)
        {
            driver = NvidiaDisplayDriver.TryOpen(out problem);
            if (driver != null || isLast || !NvidiaDisplayDriver.IsInstalled) ExitThread();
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
