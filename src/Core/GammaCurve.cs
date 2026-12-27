using System;

namespace GammaNut.Core
{
    /// <summary>
    /// Turns brightness, contrast and gamma into the 256-entry lookup table that the GPU applies per channel.
    /// The constants reproduce the NVIDIA Control Panel curve as measured by the open source
    /// WindowsDisplayAPI project (github.com/falahati/WindowsDisplayAPI).
    /// </summary>
    public static class GammaCurve
    {
        public const int Points = 256;

        /// <summary>The curve itself: an input level from 0 to 1 gives an output level from 0 to 1.</summary>
        private static double Shape(ChannelSettings channel, double input)
        {
            double brightness = (channel.Brightness - 50) / 50.0;
            double contrast = (channel.Contrast - 50) / 50.0;

            // Contrast narrows or widens the input range around its middle; brightness then slides it.
            double offset = contrast > 0 ? contrast * -25.4 : contrast * -32.0;
            double range = Points - 1 + offset * 2;
            offset += brightness * range / 5;

            // Clamp before the power: a negative base with a fractional exponent is NaN.
            double level = Math.Max(0.0, Math.Min(1.0, (input * (Points - 1) + offset) / range));
            return Math.Pow(level, 100.0 / channel.GammaHundredths);
        }

        /// <summary>The table for a monitor in normal (SDR) mode.</summary>
        public static ushort[] Build(ChannelSettings channel)
        {
            ushort[] curve = new ushort[Points];
            for (int i = 0; i < Points; i++) curve[i] = ToEntry(Shape(channel, i / (double)(Points - 1)));
            return curve;
        }

        /// <summary>
        /// The table for a monitor in HDR mode. There, table positions are not screen levels but brightness in
        /// nits on the PQ scale (SMPTE ST 2084), so the normal table would wreck the picture. This one converts
        /// to nits, applies the same curve from black up to the white of ordinary windows, and converts back.
        /// Highlights brighter than that keep their full range and only scale with the white.
        /// </summary>
        public static ushort[] BuildHdr(ChannelSettings channel, double whiteNits)
        {
            const double screenGamma = 2.2;
            double whiteScale = Math.Pow(Shape(channel, 1), screenGamma);
            ushort[] curve = new ushort[Points];
            for (int i = 0; i < Points; i++)
            {
                double signal = i / (double)(Points - 1);
                double relative = PqToNits(signal) / whiteNits;
                double adjusted = relative >= 1
                    ? relative * whiteScale
                    : Math.Pow(Shape(channel, Math.Pow(relative, 1 / screenGamma)), screenGamma);
                curve[i] = channel.Equals(ChannelSettings.Default) ? ToEntry(signal) : ToEntry(NitsToPq(adjusted * whiteNits));
            }
            return curve;
        }

        /// <summary>The red, green and blue tables back to back, which is the layout GDI expects.</summary>
        public static ushort[] BuildRamp(ColorSettings settings, DisplayInfo display)
        {
            ushort[] ramp = new ushort[Points * 3];
            ChannelSettings[] channels = { settings.Red, settings.Green, settings.Blue };
            for (int i = 0; i < channels.Length; i++)
            {
                ushort[] curve = display.IsHdr ? BuildHdr(channels[i], display.WhiteNits) : Build(channels[i]);
                curve.CopyTo(ramp, Points * i);
            }
            return ramp;
        }

        /// <summary>
        /// A copy with the end of each channel a little lower. Entries before it come down with it, because a
        /// table that falls anywhere can be refused.
        /// </summary>
        public static ushort[] LowerEnds(ushort[] ramp, int amount)
        {
            ushort[] lowered = (ushort[])ramp.Clone();
            for (int start = 0; start < lowered.Length; start += Points)
            {
                ushort end = (ushort)Math.Max(0, lowered[start + Points - 1] - amount);
                for (int i = start; i < start + Points; i++) lowered[i] = Math.Min(lowered[i], end);
            }
            return lowered;
        }

        private static ushort ToEntry(double level)
        {
            return (ushort)Math.Round(Math.Max(0, Math.Min(1, level)) * ushort.MaxValue);
        }

        // SMPTE ST 2084 constants.
        private const double M1 = 2610.0 / 16384, M2 = 2523.0 / 4096 * 128;
        private const double C1 = 3424.0 / 4096, C2 = 2413.0 / 4096 * 32, C3 = 2392.0 / 4096 * 32;
        private const double PeakNits = 10000;

        public static double PqToNits(double signal)
        {
            double power = Math.Pow(signal, 1 / M2);
            return PeakNits * Math.Pow(Math.Max(power - C1, 0) / (C2 - C3 * power), 1 / M1);
        }

        public static double NitsToPq(double nits)
        {
            double power = Math.Pow(Math.Max(0, nits) / PeakNits, M1);
            return Math.Pow((C1 + C2 * power) / (1 + C3 * power), M2);
        }

        public static bool RoughlyEqual(ushort[] a, ushort[] b, int tolerance)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (Math.Abs(a[i] - b[i]) > tolerance) return false;
            }
            return true;
        }
    }
}
