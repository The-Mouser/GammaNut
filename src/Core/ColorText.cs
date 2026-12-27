using System;
using System.Globalization;
using System.Text;

namespace GammaNut.Core
{
    /// <summary>
    /// The colour lines shared by the settings file and by exported files. Each value is one whole number
    /// (gamma has two decimals), or three separated by commas for red, green and blue.
    /// </summary>
    public sealed class ColorText
    {
        private int[] brightness = Three(ChannelSettings.DefaultPercent);
        private int[] contrast = Three(ChannelSettings.DefaultPercent);
        private int[] gamma = Three(ChannelSettings.DefaultGamma);
        private int vibrance = ColorSettings.DefaultVibrance;
        private int hue;

        /// <summary>Takes one line. Returns false when the key is not a colour setting.</summary>
        public bool TryRead(TextEntry entry)
        {
            switch (entry.Key)
            {
                case "Brightness":
                    brightness = Channels(entry, ChannelSettings.MinPercent, ChannelSettings.MaxPercent, false);
                    return true;
                case "Contrast":
                    contrast = Channels(entry, ChannelSettings.MinPercent, ChannelSettings.MaxPercent, false);
                    return true;
                case "Gamma":
                    gamma = Channels(entry, ChannelSettings.MinGamma, ChannelSettings.MaxGamma, true);
                    return true;
                case "Vibrance":
                    vibrance = Number(entry.Value, 0, 100, false, entry);
                    return true;
                case "Hue":
                    hue = Number(entry.Value, 0, ColorSettings.MaxHue, false, entry);
                    return true;
                default:
                    return false;
            }
        }

        public ColorSettings ToSettings()
        {
            return new ColorSettings(
                new ChannelSettings(brightness[0], contrast[0], gamma[0]),
                new ChannelSettings(brightness[1], contrast[1], gamma[1]),
                new ChannelSettings(brightness[2], contrast[2], gamma[2]),
                vibrance, hue);
        }

        public static void Write(StringBuilder output, ColorSettings s)
        {
            Line(output, "Brightness", Join(s.Red.Brightness, s.Green.Brightness, s.Blue.Brightness, false));
            Line(output, "Contrast", Join(s.Red.Contrast, s.Green.Contrast, s.Blue.Contrast, false));
            Line(output, "Gamma", Join(s.Red.GammaHundredths, s.Green.GammaHundredths, s.Blue.GammaHundredths, true));
            Line(output, "Vibrance", Format(s.Vibrance, false));
            Line(output, "Hue", Format(s.Hue, false));
        }

        public static void Line(StringBuilder output, string key, string value)
        {
            output.Append(key).Append(" = ").Append(value).Append("\r\n");
        }

        private static string Join(int red, int green, int blue, bool hundredths)
        {
            if (red == green && green == blue) return Format(red, hundredths);
            return Format(red, hundredths) + ", " + Format(green, hundredths) + ", " + Format(blue, hundredths);
        }

        private static string Format(int value, bool hundredths)
        {
            return hundredths
                ? (value / 100m).ToString("0.00", CultureInfo.InvariantCulture)
                : value.ToString(CultureInfo.InvariantCulture);
        }

        private static int[] Channels(TextEntry entry, int min, int max, bool hundredths)
        {
            string[] parts = entry.Value.Split(',');
            if (parts.Length == 1) return Three(Number(parts[0], min, max, hundredths, entry));
            if (parts.Length != 3) throw SectionedText.Error(entry.Line, "needs one number, or three for red, green and blue");
            return new[]
            {
                Number(parts[0], min, max, hundredths, entry),
                Number(parts[1], min, max, hundredths, entry),
                Number(parts[2], min, max, hundredths, entry)
            };
        }

        private static int Number(string text, int min, int max, bool hundredths, TextEntry entry)
        {
            text = text.Trim();
            decimal value;
            NumberStyles style = hundredths ? NumberStyles.AllowDecimalPoint : NumberStyles.None;
            if (text.Length > 6 || !decimal.TryParse(text, style, CultureInfo.InvariantCulture, out value))
            {
                throw SectionedText.Error(entry.Line, "does not hold a plain number");
            }
            if (hundredths) value *= 100;
            if (value != decimal.Truncate(value) || value < min || value > max)
            {
                throw SectionedText.Error(entry.Line, "has a value outside the allowed range");
            }
            return (int)value;
        }

        private static int[] Three(int value)
        {
            return new[] { value, value, value };
        }
    }
}
