using System;
using System.Collections.Generic;
using System.Text;
using GammaNut.Core;

namespace GammaNut.Driver
{
    /// <summary>Applies colour settings to real monitors: the curve through GDI, vibrance and hue through NVAPI.</summary>
    public sealed class NvidiaDisplayDriver : IDisplayDriver
    {
        private NvApi api;
        private bool loaded;
        private string loadProblem;
        private List<DisplayInfo> displays;

        /// <summary>True once GammaNut has looked for the NVIDIA driver and not found it.</summary>
        public bool IsNvidiaMissing
        {
            get { return loaded && api == null; }
        }

        /// <summary>Loads the NVIDIA library at the first real use, so that starting with Windows leaves it alone.</summary>
        private bool TryFindDisplay(DisplayInfo display, out IntPtr handle)
        {
            if (!loaded)
            {
                loaded = true;
                api = NvApi.TryLoad(out loadProblem);
            }
            handle = IntPtr.Zero;
            return api != null && api.TryFindDisplay(display.DeviceName, out handle);
        }

        /// <summary>Call when monitors are plugged in or modes change.</summary>
        public void ForgetDisplays()
        {
            displays = null;
        }

        public IList<DisplayInfo> GetDisplays()
        {
            return displays ?? (displays = DisplayCatalog.List());
        }

        public ApplyProblems Apply(DisplayInfo display, ColorSettings settings, bool withCurve)
        {
            ApplyProblems problems = ApplyProblems.None;
            if (withCurve && !GdiGamma.Set(display.DeviceName, GammaCurve.BuildRamp(settings, display))) problems |= ApplyProblems.CurveRefused;

            IntPtr handle;
            if (!TryFindDisplay(display, out handle)) return problems | ApplyProblems.NotNvidia;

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

        /// <summary>A plain text summary for bug reports. It holds no user name, path or serial number.</summary>
        public string Describe()
        {
            StringBuilder text = new StringBuilder();
            ForgetDisplays();
            foreach (DisplayInfo display in GetDisplays())
            {
                text.AppendLine(display.DeviceName + " " + display.FriendlyName
                    + (display.IsPrimary ? ", primary" : "") + (display.IsHdr ? ", HDR on, white " + display.WhiteNits.ToString("0") + " nits" : ""));
                IntPtr handle;
                if (!TryFindDisplay(display, out handle))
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
            return "NVIDIA driver: " + (api == null ? "not available, " + loadProblem : api.DriverVersion) + Environment.NewLine + text;
        }
    }
}
