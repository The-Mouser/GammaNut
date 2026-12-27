using System;

namespace GammaNut.Core
{
    /// <summary>Brightness, contrast and gamma for one colour channel, in NVIDIA Control Panel units.</summary>
    public struct ChannelSettings : IEquatable<ChannelSettings>
    {
        public const int MinPercent = 0;
        public const int MaxPercent = 100;
        public const int DefaultPercent = 50;

        // Gamma is held in hundredths so that values compare, save and load exactly.
        public const int MinGamma = 30;
        public const int MaxGamma = 280;
        public const int DefaultGamma = 100;

        public readonly int Brightness;
        public readonly int Contrast;
        public readonly int GammaHundredths;

        public ChannelSettings(int brightness, int contrast, int gammaHundredths)
        {
            Brightness = Limits.Clamp(brightness, MinPercent, MaxPercent);
            Contrast = Limits.Clamp(contrast, MinPercent, MaxPercent);
            GammaHundredths = Limits.Clamp(gammaHundredths, MinGamma, MaxGamma);
        }

        public static ChannelSettings Default
        {
            get { return new ChannelSettings(DefaultPercent, DefaultPercent, DefaultGamma); }
        }

        public bool Equals(ChannelSettings other)
        {
            return Brightness == other.Brightness
                && Contrast == other.Contrast
                && GammaHundredths == other.GammaHundredths;
        }

        public override bool Equals(object obj)
        {
            return obj is ChannelSettings && Equals((ChannelSettings)obj);
        }

        public override int GetHashCode()
        {
            return Brightness | (Contrast << 8) | (GammaHundredths << 16);
        }
    }

    /// <summary>One complete picture: three channel curves plus digital vibrance and hue. Immutable.</summary>
    public sealed class ColorSettings : IEquatable<ColorSettings>
    {
        public const int DefaultVibrance = 50;
        public const int MaxHue = 359;

        public readonly ChannelSettings Red;
        public readonly ChannelSettings Green;
        public readonly ChannelSettings Blue;

        /// <summary>0 to 100, where 50 is the driver default.</summary>
        public readonly int Vibrance;

        /// <summary>0 to 359 degrees.</summary>
        public readonly int Hue;

        public static readonly ColorSettings Default = new ColorSettings(
            ChannelSettings.Default, ChannelSettings.Default, ChannelSettings.Default, DefaultVibrance, 0);

        public ColorSettings(ChannelSettings red, ChannelSettings green, ChannelSettings blue, int vibrance, int hue)
        {
            Red = red;
            Green = green;
            Blue = blue;
            Vibrance = Limits.Clamp(vibrance, 0, 100);
            Hue = Limits.Clamp(hue, 0, MaxHue);
        }

        public bool ChannelsMatch
        {
            get { return Red.Equals(Green) && Green.Equals(Blue); }
        }

        /// <summary>True when only vibrance or hue differ, if anything does.</summary>
        public bool HasSameCurve(ColorSettings other)
        {
            return Red.Equals(other.Red) && Green.Equals(other.Green) && Blue.Equals(other.Blue);
        }

        public bool Equals(ColorSettings other)
        {
            return other != null && HasSameCurve(other) && Vibrance == other.Vibrance && Hue == other.Hue;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as ColorSettings);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Red.GetHashCode();
                hash = hash * 397 ^ Green.GetHashCode();
                hash = hash * 397 ^ Blue.GetHashCode();
                hash = hash * 397 ^ Vibrance;
                return hash * 397 ^ Hue;
            }
        }
    }

    public static class Limits
    {
        public static int Clamp(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }
}
