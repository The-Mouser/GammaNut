using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GammaNut.App
{
    /// <summary>What GammaNut asks Windows, and the two things it can change in the registry, both only when the user asks.</summary>
    internal static class WindowsSettings
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName = "GammaNut";
        private const string ColorKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM";
        private const string RangeName = "GdiIcmGammaRange";
        private const int FullRange = 256;
        private const int RunningFullScreenGame = 3;

        public static bool StartsWithWindows
        {
            get
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    return key != null && key.GetValue(RunName) != null;
                }
            }
            set
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue(RunName, "\"" + Application.ExecutablePath + "\" " + Program.TrayArgument);
                    else key.DeleteValue(RunName, false);
                }
            }
        }

        /// <summary>True when the app runs from inside a zip that was opened but not extracted.</summary>
        public static bool RunsFromTemporaryFolder
        {
            get { return Application.ExecutablePath.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase); }
        }

        /// <summary>
        /// True while a game owns the whole screen. Anything drawn on top would push it out of that mode for a
        /// moment, and the screen would go black.
        /// </summary>
        public static bool IsFullScreenGameRunning
        {
            get
            {
                int state;
                return SHQueryUserNotificationState(out state) == 0 && state == RunningFullScreenGame;
            }
        }

        /// <summary>Windows normally refuses very strong curves. This is its own switch for allowing them.</summary>
        public static bool FullRangeAllowed
        {
            get
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(ColorKey))
                {
                    object value = key == null ? null : key.GetValue(RangeName);
                    return value is int && (int)value >= FullRange;
                }
            }
        }

        /// <summary>Shows the Windows administrator prompt and sets the switch. Returns false if declined.</summary>
        public static bool AllowFullRange()
        {
            ProcessStartInfo start = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "reg.exe"),
                Arguments = "add \"HKLM\\" + ColorKey + "\" /v " + RangeName + " /t REG_DWORD /d " + FullRange + " /f",
                Verb = "runas",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            try
            {
                using (Process process = Process.Start(start)) process.WaitForExit();
            }
            catch (Win32Exception)
            {
                return false;
            }
            return FullRangeAllowed;
        }

        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out int state);
    }
}
