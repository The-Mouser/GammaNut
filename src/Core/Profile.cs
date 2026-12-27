using System;
using System.Collections.Generic;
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

        /// <summary>The monitors this profile changes. Empty means every monitor.</summary>
        public IList<string> DisplayIds = new string[0];

        /// <summary>The picture on this profile's stream deck key: a name from <see cref="KeyIcons"/>.</summary>
        public string KeyIcon = KeyIcons.Curve;

        /// <summary>The text on that key. Null follows the profile's name, and "" shows no text.</summary>
        public string KeyText;

        /// <summary>The applied settings: the ones that are saved, exported and used after a restart.</summary>
        public ColorSettings Settings = ColorSettings.Default;

        /// <summary>Changes that are on screen but not applied yet, or null. No file ever holds them.</summary>
        public ColorSettings Preview;

        /// <summary>What a monitor shows while it has this profile.</summary>
        public ColorSettings Shown
        {
            get { return Preview ?? Settings; }
        }

        public void ApplyPreview()
        {
            Settings = Shown;
            Preview = null;
        }

        public bool Covers(string displayId)
        {
            if (DisplayIds.Count == 0) return true;
            foreach (string id in DisplayIds)
            {
                if (string.Equals(id, displayId, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public Profile Clone()
        {
            Profile copy = (Profile)MemberwiseClone();
            copy.Preview = null;
            return copy;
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
