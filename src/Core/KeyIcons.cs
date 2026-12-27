using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace GammaNut.Core
{
    /// <summary>
    /// The names of the icons a stream deck key can have. A name is either on the built-in list or a picture of
    /// the user's own, named after its contents. Anything else reads as the curve, so a name can never be a path.
    /// </summary>
    public static class KeyIcons
    {
        /// <summary>The profile's own gamma curve. This is what a key shows until something else is chosen.</summary>
        public const string Curve = "Curve";

        public static readonly string[] BuiltIn =
        {
            Curve, "Sun", "Moon", "Eye", "Crosshair", "Flashlight", "Lightning", "Flame", "Skull", "Controller", "Film",
            "Monitor", "Chat", "Star", "Heart", "Peanut"
        };

        private const string PicturePrefix = "Picture-";
        private const int DigestLength = 32;

        public static bool IsPicture(string icon)
        {
            if (icon.Length != PicturePrefix.Length + DigestLength || !icon.StartsWith(PicturePrefix, StringComparison.Ordinal)) return false;
            for (int i = PicturePrefix.Length; i < icon.Length; i++)
            {
                if ("0123456789abcdef".IndexOf(icon[i]) < 0) return false;
            }
            return true;
        }

        public static string NameFor(byte[] picture)
        {
            StringBuilder name = new StringBuilder(PicturePrefix);
            using (SHA256 hash = SHA256.Create())
            {
                byte[] digest = hash.ComputeHash(picture);
                for (int i = 0; i < DigestLength / 2; i++) name.Append(digest[i].ToString("x2", CultureInfo.InvariantCulture));
            }
            return name.ToString();
        }

        public static string Clean(string icon)
        {
            return Array.IndexOf(BuiltIn, icon) >= 0 || IsPicture(icon) ? icon : Curve;
        }
    }
}
