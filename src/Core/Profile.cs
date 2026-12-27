using System.Globalization;
using System.Text;

namespace GammaNut.Core
{
    /// <summary>A named set of colour settings that lives in one of the ten slots.</summary>
    public sealed class Profile
    {
        public const int MaxNameLength = 32;

        public int Slot;
        public string Name = "";
        public Hotkey Hotkey;

        /// <summary>The monitor this profile changes, or an empty string for every monitor.</summary>
        public string DisplayId = "";

        public ColorSettings Settings = ColorSettings.Default;

        public Profile Clone()
        {
            return (Profile)MemberwiseClone();
        }

        /// <summary>
        /// Reduces text to what a name may hold: one line of letters, digits, spaces and a few harmless marks,
        /// up to a fixed length. Slashes, quotes, angle brackets, percent signs and control or invisible
        /// characters are dropped, so a name can never read as a path, a link, markup or a command.
        /// </summary>
        public static string CleanName(string text)
        {
            if (text == null) return "";
            StringBuilder clean = new StringBuilder();
            foreach (char c in text)
            {
                if (IsNameCharacter(c)) clean.Append(c);
            }
            string name = clean.ToString().Trim();
            return name.Length <= MaxNameLength ? name : name.Substring(0, MaxNameLength).TrimEnd();
        }

        private static bool IsNameCharacter(char c)
        {
            if (c == ' ' || "-_.,()+#!'&".IndexOf(c) >= 0) return true;
            switch (char.GetUnicodeCategory(c))
            {
                case UnicodeCategory.UppercaseLetter:
                case UnicodeCategory.LowercaseLetter:
                case UnicodeCategory.TitlecaseLetter:
                case UnicodeCategory.ModifierLetter:
                case UnicodeCategory.OtherLetter:
                case UnicodeCategory.NonSpacingMark:
                case UnicodeCategory.SpacingCombiningMark:
                case UnicodeCategory.DecimalDigitNumber:
                    return true;
                default:
                    return false;
            }
        }
    }
}
