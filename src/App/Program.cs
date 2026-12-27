using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using GammaNut.Core;

namespace GammaNut.App
{
    internal static class Program
    {
        /// <summary>Starts without opening the window. Used when Windows starts the app.</summary>
        public const string TrayArgument = "--tray";

        public static readonly string DataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GammaNut");

        private static AppController controller;
        private static string lastReport;

        [STAThread]
        private static void Main(string[] arguments)
        {
            int showMessage = RegisterWindowMessage("GammaNut.Show");
            bool first;
            using (new Mutex(true, @"Local\GammaNut", out first))
            {
                if (!first)
                {
                    IntPtr everyWindow = new IntPtr(0xFFFF);
                    AllowSetForegroundWindow(-1);
                    PostMessage(everyWindow, showMessage, IntPtr.Zero, IntPtr.Zero);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e) { Report(e.Exception); };

                bool startHidden = Array.IndexOf(arguments, TrayArgument) >= 0;
                StartGuard guard = new StartGuard(Path.Combine(DataFolder, "starting.txt"));
                IDisplayDriver driver = StartupCheck.Run(showMessage, guard, ref startHidden);
                if (driver == null) return;
                using (controller = new AppController(showMessage, startHidden, driver, guard))
                {
                    Application.Run(controller);
                }
            }
        }

        private static void Report(Exception problem)
        {
            if (controller != null) controller.StopAfterError();
            // The same problem again would only add noise.
            string report = problem.ToString();
            if (report == lastReport) return;
            lastReport = report;

            string log = Path.Combine(DataFolder, "errors.txt");
            try
            {
                Directory.CreateDirectory(DataFolder);
                File.AppendAllText(log, DateTime.Now.ToString("s") + " " + report + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            MessageBox.Show("Something went wrong: " + problem.Message + "\n\nDetails are in " + log,
                "GammaNut", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegisterWindowMessage(string name);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AllowSetForegroundWindow(int processId);
    }
}
