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
    }

    [Flags]
    public enum ApplyProblems
    {
        None = 0,
        NoDisplay = 1,
        CurveRefused = 2,
        VibranceFailed = 4,
        HueFailed = 8,
        NotNvidia = 16,
        Hdr = 32
    }

    public interface IDisplayDriver
    {
        IList<DisplayInfo> GetDisplays();
        ApplyProblems Apply(DisplayInfo display, ColorSettings settings);
        bool IsApplied(DisplayInfo display, ColorSettings settings);
    }
}
