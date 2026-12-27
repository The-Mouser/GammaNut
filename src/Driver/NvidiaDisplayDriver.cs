using System;
using System.Collections.Generic;
using System.Text;
using GammaNut.Core;

namespace GammaNut.Driver
{
    /// <summary>Applies colour settings to real monitors: the curve through GDI, vibrance and hue through NVAPI.</summary>
    public sealed class NvidiaDisplayDriver : IDisplayDriver
    {
        private readonly NvApi api;
        private readonly string loadProblem;
        private List<DisplayInfo> displays;

        public NvidiaDisplayDriver()
        {
            api = NvApi.TryLoad(out loadProblem);
        }

        public bool HasNvidiaDriver
        {
            get { return api != null; }
        }

        /// <summary>Call when monitors are plugged in or modes change.</summary>
        public void ForgetDisplays()
        {
            displays = null;
        }

        public IList<DisplayInfo> GetDisplays()
        {
            if (displays == null)
            {
                displays = DisplayCatalog.List();
                foreach (DisplayInfo display in displays)
                {
                    IntPtr handle;
                    display.IsNvidia = api != null && api.TryFindDisplay(display.DeviceName, out handle);
                }
            }
            return displays;
        }

        public ApplyProblems Apply(DisplayInfo display, ColorSettings settings)
        {
            ApplyProblems problems = ApplyProblems.None;
            if (!GdiGamma.Set(display.DeviceName, GammaCurve.BuildRamp(settings, display))) problems |= ApplyProblems.CurveRefused;

            IntPtr handle;
            if (api == null || !api.TryFindDisplay(display.DeviceName, out handle)) return problems | ApplyProblems.NotNvidia;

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

        public bool IsApplied(DisplayInfo display, ColorSettings settings)
        {
            if (!GdiGamma.Matches(display.DeviceName, GammaCurve.BuildRamp(settings, display))) return false;

            IntPtr handle;
            if (api == null || !api.TryFindDisplay(display.DeviceName, out handle)) return true;
            VibranceLevel vibrance;
            if (api.TryGetVibrance(handle, out vibrance) && vibrance.Current != vibrance.FromPercent(settings.Vibrance)) return false;
            int angle;
            return !api.TryGetHue(handle, out angle) || angle == settings.Hue;
        }

        /// <summary>A plain text summary for bug reports. It holds no user name, path or serial number.</summary>
        public string Describe()
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("NVIDIA driver: " + (api == null ? "not available, " + loadProblem : api.DriverVersion));
            ForgetDisplays();
            foreach (DisplayInfo display in GetDisplays())
            {
                text.AppendLine(display.DeviceName + " " + display.FriendlyName
                    + (display.IsPrimary ? ", primary" : "") + (display.IsHdr ? ", HDR on, white " + display.WhiteNits.ToString("0") + " nits" : ""));
                IntPtr handle;
                if (api == null || !api.TryFindDisplay(display.DeviceName, out handle))
                {
                    text.AppendLine("  not driven by NVIDIA");
                    continue;
                }
                VibranceLevel v;
                text.AppendLine(api.TryGetVibrance(handle, out v)
                    ? "  vibrance " + v.Current + ", range " + v.Min + " to " + v.Max + ", default " + v.Default
                        + (v.Extended ? "" : " (older call)")
                    : "  vibrance not available");
                int angle;
                text.AppendLine(api.TryGetHue(handle, out angle) ? "  hue " + angle : "  hue not available");
            }
            return text.ToString();
        }
    }
}
