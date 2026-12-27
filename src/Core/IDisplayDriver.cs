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
        public bool IsNvidia;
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
        HueFailed = 8,
        NotNvidia = 16
    }

    public interface IDisplayDriver
    {
        IList<DisplayInfo> GetDisplays();
        ApplyProblems Apply(DisplayInfo display, ColorSettings settings);
        bool IsApplied(DisplayInfo display, ColorSettings settings);
    }
}
