using System;
using System.Collections.Generic;
using System.Text;
using GammaNut.Core;

namespace GammaNut.Driver
{
    /// <summary>
    /// Applies colour settings to the monitors that an NVIDIA card drives: the curve through GDI, vibrance and
    /// hue through NVAPI. There is no way to create one without a working NVIDIA card and driver.
    /// </summary>
    public sealed class NvidiaDisplayDriver : IDisplayDriver
    {
        private readonly NvApi api;
        private List<DisplayInfo> displays;
        private List<DisplayInfo> others;

        private NvidiaDisplayDriver(NvApi api)
        {
            this.api = api;
        }

        /// <summary>False when no NVIDIA driver is installed at all, so that waiting for one is pointless.</summary>
        public static bool IsInstalled
        {
            get { return NvApi.IsInstalled; }
        }

        /// <summary>Returns null, with the reason, when the PC has no NVIDIA card with a working driver.</summary>
        public static NvidiaDisplayDriver TryOpen(out string problem)
        {
            NvApi api = NvApi.TryLoad(out problem);
            return api == null ? null : new NvidiaDisplayDriver(api);
        }

        public void ForgetDisplays()
        {
            displays = null;
        }

        public IList<DisplayInfo> GetDisplays()
        {
            if (displays == null) ListDisplays();
            return displays;
        }

        public IList<DisplayInfo> GetOtherDisplays()
        {
            if (displays == null) ListDisplays();
            return others;
        }

        private void ListDisplays()
        {
            displays = new List<DisplayInfo>();
            others = new List<DisplayInfo>();
            foreach (DisplayInfo display in DisplayCatalog.List())
            {
                IntPtr handle;
                (api.TryFindDisplay(display.DeviceName, out handle) ? displays : others).Add(display);
            }
        }

        public ApplyProblems Apply(DisplayInfo display, ColorSettings settings, bool withCurve)
        {
            // Asked again right before every change, because Windows can hand the name to another card's monitor.
            IntPtr handle;
            if (!api.TryFindDisplay(display.DeviceName, out handle)) return ApplyProblems.NoDisplay;

            ApplyProblems problems = ApplyProblems.None;
            if (withCurve && !GdiGamma.Set(display.DeviceName, GammaCurve.BuildRamp(settings, display))) problems |= ApplyProblems.CurveRefused;

            VibranceLevel vibrance;
            if (!api.TryGetVibrance(handle, out vibrance)) problems |= ApplyProblems.VibranceFailed;
            else
            {
                int level = vibrance.FromPercent(settings.Vibrance);
                if (level != vibrance.Current && !api.SetVibrance(handle, vibrance, level)) problems |= ApplyProblems.VibranceFailed;
            }

            int angle;
            if (!api.TryGetHue(handle, out angle)) problems |= ApplyProblems.HueFailed;
            else if (angle != settings.Hue && !api.SetHueAngle(handle, settings.Hue)) problems |= ApplyProblems.HueFailed;
            return problems;
        }

        public bool HasCurve(DisplayInfo display, ColorSettings settings)
        {
            return GdiGamma.Matches(display.DeviceName, GammaCurve.BuildRamp(settings, display));
        }

        public string Describe()
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("NVIDIA driver: " + api.DriverVersion);
            ForgetDisplays();
            foreach (DisplayInfo display in GetDisplays())
            {
                text.AppendLine(DescribeDisplay(display));
                IntPtr handle;
                if (!api.TryFindDisplay(display.DeviceName, out handle)) continue;
                VibranceLevel v;
                text.AppendLine(api.TryGetVibrance(handle, out v)
                    ? "  vibrance " + v.Current + ", range " + v.Min + " to " + v.Max + ", default " + v.Default
                        + (v.Extended ? "" : " (older call)")
                    : "  vibrance not available");
                int angle;
                text.AppendLine(api.TryGetHue(handle, out angle) ? "  hue " + angle : "  hue not available");
            }
            foreach (DisplayInfo display in GetOtherDisplays()) text.AppendLine(DescribeDisplay(display) + ", left alone, not on the NVIDIA card");
            return text.ToString();
        }

        private static string DescribeDisplay(DisplayInfo display)
        {
            return display.DeviceName + " " + display.FriendlyName + (display.IsPrimary ? ", primary" : "")
                + (display.IsHdr ? ", HDR on, white " + display.WhiteNits.ToString("0") + " nits" : "");
        }
    }
}
