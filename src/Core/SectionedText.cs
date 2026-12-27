using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GammaNut.Core
{
    /// <summary>A file could not be accepted. The message is written for the person using the app.</summary>
    public sealed class ProfileFormatException : Exception
    {
        public ProfileFormatException(string message) : base(message) { }
    }

    /// <summary>One [Name] block of "key = value" lines.</summary>
    public sealed class TextSection
    {
        public readonly string Name;
        public readonly int Line;
        public readonly List<TextEntry> Entries = new List<TextEntry>();

        public TextSection(string name, int line)
        {
            Name = name;
            Line = line;
        }
    }

    public struct TextEntry
    {
        public readonly string Key;
        public readonly string Value;
        public readonly int Line;

        public TextEntry(string key, string value, int line)
        {
            Key = key;
            Value = value;
            Line = line;
        }
    }

    /// <summary>
    /// Splits plain text into sections of "key = value" strings. This is the only parser that touches a file,
    /// and it does nothing except cut strings: there is no object deserialization, no type name, no include,
    /// no expression and no path in the format. Size, line and count limits apply before anything is kept.
    /// </summary>
    public static class SectionedText
    {
        public const int MaxBytes = 32 * 1024;
        private const int MaxLines = 1000;
        private const int MaxLineLength = 512;

        /// <summary>Reads at most MaxBytes, whatever length the file system reports.</summary>
        public static string ReadLimited(Stream stream)
        {
            byte[] buffer = new byte[MaxBytes + 1];
            int length = 0;
            int read;
            while (length < buffer.Length && (read = stream.Read(buffer, length, buffer.Length - length)) > 0)
            {
                length += read;
            }
            if (length > MaxBytes) throw new ProfileFormatException("The file is too large to be a profile file.");

            int start = length >= 3 && buffer[0] == 0xEF && buffer[1] == 0xBB && buffer[2] == 0xBF ? 3 : 0;
            try
            {
                return new UTF8Encoding(false, true).GetString(buffer, start, length - start);
            }
            catch (DecoderFallbackException)
            {
                throw new ProfileFormatException("The file is not a plain text file.");
            }
        }

        public static List<TextSection> Parse(string text)
        {
            foreach (char c in text)
            {
                if (c < ' ' && c != '\r' && c != '\n' && c != '\t')
                {
                    throw new ProfileFormatException("The file is not a plain text file.");
                }
            }

            string[] lines = text.Replace("\r\n", "\n").Split('\n', '\r');
            if (lines.Length > MaxLines) throw new ProfileFormatException("The file has too many lines.");

            List<TextSection> sections = new List<TextSection>();
            TextSection current = null;
            for (int i = 0; i < lines.Length; i++)
            {
                int number = i + 1;
                string line = lines[i].Trim();
                if (line.Length > MaxLineLength) throw Error(number, "is too long");
                if (line.Length == 0 || line[0] == '#') continue;

                if (line[0] == '[')
                {
                    if (line[line.Length - 1] != ']') throw Error(number, "is not a valid heading");
                    current = new TextSection(line.Substring(1, line.Length - 2).Trim(), number);
                    sections.Add(current);
                    continue;
                }

                int equals = line.IndexOf('=');
                if (equals <= 0) throw Error(number, "is not a setting");
                if (current == null) throw Error(number, "comes before any heading");
                current.Entries.Add(new TextEntry(
                    line.Substring(0, equals).Trim(), line.Substring(equals + 1).Trim(), number));
            }
            return sections;
        }

        public static ProfileFormatException Error(int line, string problem)
        {
            return new ProfileFormatException("Line " + line + " " + problem + ".");
        }
    }
}
