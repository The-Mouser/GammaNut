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

        public static ushort[] Build(ChannelSettings channel)
        {
            double brightness = (channel.Brightness - 50) / 50.0;
            double contrast = (channel.Contrast - 50) / 50.0;
            double exponent = 100.0 / channel.GammaHundredths;

            // Contrast narrows or widens the input range around its middle; brightness then slides it.
            double offset = contrast > 0 ? contrast * -25.4 : contrast * -32.0;
            double range = Points - 1 + offset * 2;
            offset += brightness * range / 5;

            ushort[] curve = new ushort[Points];
            for (int i = 0; i < Points; i++)
            {
                // Clamp before the power: a negative base with a fractional exponent is NaN.
                double level = Math.Max(0.0, Math.Min(1.0, (i + offset) / range));
                curve[i] = (ushort)Math.Round(Math.Pow(level, exponent) * ushort.MaxValue);
            }
            return curve;
        }

        /// <summary>The red, green and blue tables back to back, which is the layout GDI expects.</summary>
        public static ushort[] BuildRamp(ColorSettings settings)
        {
            ushort[] ramp = new ushort[Points * 3];
            Build(settings.Red).CopyTo(ramp, 0);
            Build(settings.Green).CopyTo(ramp, Points);
            Build(settings.Blue).CopyTo(ramp, Points * 2);
            return ramp;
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
