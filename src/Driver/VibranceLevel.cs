using System;

namespace GammaNut.Driver
{
    /// <summary>
    /// Converts between the driver's vibrance units, which differ between driver generations, and the 0 to 100
    /// scale of the NVIDIA slider, where 50 is always the default.
    /// </summary>
    public struct VibranceLevel
    {
        public readonly int Current;
        public readonly int Min;
        public readonly int Max;
        public readonly int Default;
        public readonly bool Extended;

        public VibranceLevel(int current, int min, int max, int defaultLevel, bool extended)
        {
            Current = current;
            Min = min;
            Max = max;
            Default = defaultLevel;
            Extended = extended;
        }

        public int FromPercent(int percent)
        {
            int span = percent >= 50 ? Max - Default : Default - Min;
            return Default + (int)Math.Round((percent - 50) / 50.0 * span, MidpointRounding.AwayFromZero);
        }
    }
}
