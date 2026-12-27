using System;
using System.Collections.Generic;

namespace GammaNut.Core
{
    public sealed class DisplayInfo
    {
        /// <summary>The monitor's device path. It stays the same across restarts on the same port.</summary>
        public string Id;

        /// <summary>The Windows name, such as \\.\DISPLAY1. It can change when monitors are plugged in.</summary>
        public string DeviceName;

        public string FriendlyName;
        public bool IsPrimary;
        public bool IsHdr;

        /// <summary>How bright Windows shows ordinary white in HDR mode ("SDR content brightness").</summary>
        public double WhiteNits = 200;

        /// <summary>The number in the Windows name. It tells two monitors of the same model apart.</summary>
        public string Number
        {
            get { return DeviceName.Substring(DeviceName.Length - DigitsAtEnd(DeviceName)); }
        }

        private static int DigitsAtEnd(string text)
        {
            int count = 0;
            while (count < text.Length && char.IsDigit(text[text.Length - 1 - count])) count++;
            return count;
        }
    }

    [Flags]
    public enum ApplyProblems
    {
        None = 0,
        NoDisplay = 1,
        CurveRefused = 2,
        VibranceFailed = 4,
        HueFailed = 8
    }

    public interface IDisplayDriver
    {
        /// <summary>The monitors that the NVIDIA card drives. GammaNut never touches any other.</summary>
        IList<DisplayInfo> GetDisplays();

        /// <summary>The other monitors of the PC, only to explain why they are left alone.</summary>
        IList<DisplayInfo> GetOtherDisplays();

        /// <summary>Call when monitors are plugged in or modes change.</summary>
        void ForgetDisplays();

        /// <summary>Sets vibrance and hue, and the curve too unless only the other two have changed.</summary>
        ApplyProblems Apply(DisplayInfo display, ColorSettings settings, bool withCurve);

        /// <summary>Whether the monitor still has the curve of these settings. Called every few seconds, so it has to be light.</summary>
        bool HasCurve(DisplayInfo display, ColorSettings settings);

        /// <summary>A plain text summary for bug reports. It holds no user name, path or serial number.</summary>
        string Describe();
    }
}
