namespace GammaNut.Core
{
    /// <summary>
    /// Looks at the first bytes of a picture before Windows decodes it. Only PNG and JPEG pass, and only at a
    /// sensible size. That keeps out the rarely used formats that Windows would also open, such as metafiles,
    /// and small files that would unpack to an enormous picture.
    /// </summary>
    public static class PictureHeader
    {
        public const int MaxFileBytes = 10 * 1024 * 1024;
        private const int MaxSide = 8192;
        private const int MaxPixels = 40 * 1000 * 1000;

        public static bool IsAcceptable(byte[] file)
        {
            int width, height;
            return file.Length <= MaxFileBytes
                && (TryReadPng(file, out width, out height) || TryReadJpeg(file, out width, out height))
                && width > 0 && height > 0 && width <= MaxSide && height <= MaxSide && width * height <= MaxPixels;
        }

        private static bool TryReadPng(byte[] file, out int width, out int height)
        {
            width = height = 0;
            byte[] start = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52 };
            if (file.Length < start.Length + 8) return false;
            for (int i = 0; i < start.Length; i++)
            {
                if (file[i] != start[i]) return false;
            }
            // A size above 65535 does not fit the two lower bytes, so the upper two have to be zero.
            if (Word(file, 16) != 0 || Word(file, 20) != 0) return false;
            width = Word(file, 18);
            height = Word(file, 22);
            return true;
        }

        /// <summary>Walks from marker to marker until the one that holds the size.</summary>
        private static bool TryReadJpeg(byte[] file, out int width, out int height)
        {
            width = height = 0;
            if (file.Length < 4 || file[0] != 0xFF || file[1] != 0xD8) return false;
            int at = 2;
            while (at + 9 <= file.Length && file[at] == 0xFF)
            {
                int marker = file[at + 1];
                if (marker == 0xFF)
                {
                    at++;
                    continue;
                }
                bool holdsSize = marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC;
                if (holdsSize)
                {
                    height = Word(file, at + 5);
                    width = Word(file, at + 7);
                    return true;
                }
                int length = Word(file, at + 2);
                if (length < 2 || marker == 0xD9 || marker == 0xDA) return false;
                at += 2 + length;
            }
            return false;
        }

        private static int Word(byte[] file, int at)
        {
            return file[at] << 8 | file[at + 1];
        }
    }
}
