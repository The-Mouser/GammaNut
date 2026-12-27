using System;
using System.Runtime.InteropServices;
using GammaNut.Core;

namespace GammaNut.Driver
{
    /// <summary>
    /// Loads the per-monitor lookup table through GDI. NVIDIA's public API has no call for the brightness,
    /// contrast and gamma sliders; the table they produce is reached through this Windows function.
    /// </summary>
    internal static class GdiGamma
    {
        // Drivers may round table entries, for example to 10 bits. A refused table is off by far more.
        private const int Tolerance = 0x180;

        private static int nudge;

        /// <summary>
        /// Loads a table and reads it back. Windows can report success and still ignore a table that it finds
        /// too extreme, so only the read-back shows whether it took effect.
        /// </summary>
        public static bool Set(string deviceName, ushort[] ramp)
        {
            // Some drivers skip a table that equals the last one, even after sleep has wiped the hardware copy.
            // Moving the final entries by an invisible amount makes each table unique.
            nudge = (nudge + 1) % 5;
            ushort[] unique = (ushort[])ramp.Clone();
            for (int last = GammaCurve.Points - 1; last < unique.Length; last += GammaCurve.Points)
            {
                unique[last] = (ushort)(unique[last] > ushort.MaxValue - 5 ? unique[last] - nudge : unique[last] + nudge);
            }

            IntPtr dc = CreateDC(deviceName, deviceName, null, IntPtr.Zero);
            if (dc == IntPtr.Zero) return false;
            try
            {
                if (!SetDeviceGammaRamp(dc, unique)) return false;
                ushort[] actual = new ushort[GammaCurve.Points * 3];
                return !GetDeviceGammaRamp(dc, actual) || GammaCurve.RoughlyEqual(unique, actual, Tolerance);
            }
            finally
            {
                DeleteDC(dc);
            }
        }

        public static bool Matches(string deviceName, ushort[] ramp)
        {
            IntPtr dc = CreateDC(deviceName, deviceName, null, IntPtr.Zero);
            if (dc == IntPtr.Zero) return true;
            try
            {
                ushort[] actual = new ushort[GammaCurve.Points * 3];
                return !GetDeviceGammaRamp(dc, actual) || GammaCurve.RoughlyEqual(ramp, actual, Tolerance);
            }
            finally
            {
                DeleteDC(dc);
            }
        }

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateDC(string driver, string device, string port, IntPtr mode);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteDC(IntPtr dc);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetDeviceGammaRamp(IntPtr dc, [In] ushort[] ramp);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetDeviceGammaRamp(IntPtr dc, [Out] ushort[] ramp);
    }
}
