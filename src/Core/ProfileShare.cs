using System;
using System.Collections.Generic;
using System.Text;

namespace GammaNut.Core
{
    /// <summary>
    /// The text file that people exchange. It carries a name and colour numbers and nothing else: no hotkeys,
    /// no monitor identifiers and no app settings. Reading is all or nothing. A single unknown heading, unknown
    /// setting, repeated setting or out-of-range number rejects the whole file.
    /// </summary>
    public static class ProfileShare
    {
        public const string FileExtension = ".txt";
        private const string Heading = "GammaNut profiles";
        private const string FormatVersion = "1";

        public static string Export(IEnumerable<Profile> profiles)
        {
            StringBuilder output = new StringBuilder();
            output.Append("# Shared display profiles for GammaNut. This is plain text.\r\n");
            output.Append("[").Append(Heading).Append("]\r\n");
            ColorText.Line(output, "Version", FormatVersion);
            foreach (Profile profile in profiles)
            {
                output.Append("\r\n[Profile]\r\n");
                ColorText.Line(output, "Name", Profile.CleanName(profile.Name));
                ColorText.Write(output, profile.Settings);
            }
            return output.ToString();
        }

        /// <summary>Returns profiles that have a name and settings but no slot, hotkey or monitor.</summary>
        public static List<Profile> Import(string text)
        {
            List<TextSection> sections = SectionedText.Parse(text);
            if (sections.Count == 0 || sections[0].Name != Heading)
            {
                throw new ProfileFormatException("This is not an GammaNut profile file.");
            }
            List<TextEntry> header = sections[0].Entries;
            if (header.Count != 1 || header[0].Key != "Version" || header[0].Value != FormatVersion)
            {
                throw new ProfileFormatException("This file was made for a different version of GammaNut.");
            }
            if (sections.Count == 1) throw new ProfileFormatException("The file has no profiles in it.");
            if (sections.Count - 1 > ProfileStore.SlotCount)
            {
                throw new ProfileFormatException("The file has more than " + ProfileStore.SlotCount + " profiles.");
            }

            List<Profile> profiles = new List<Profile>();
            for (int i = 1; i < sections.Count; i++) profiles.Add(ReadProfile(sections[i]));
            return profiles;
        }

        private static Profile ReadProfile(TextSection section)
        {
            if (section.Name != "Profile") throw SectionedText.Error(section.Line, "has an unknown heading");

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            ColorText color = new ColorText();
            string name = null;
            foreach (TextEntry entry in section.Entries)
            {
                if (!seen.Add(entry.Key)) throw SectionedText.Error(entry.Line, "repeats a setting");
                if (entry.Key == "Name")
                {
                    name = entry.Value;
                    if (name.Length == 0 || name != Profile.CleanName(name))
                    {
                        throw SectionedText.Error(entry.Line, "has a name that is not allowed");
                    }
                }
                else if (!color.TryRead(entry))
                {
                    throw SectionedText.Error(entry.Line, "has an unknown setting");
                }
            }
            if (seen.Count != 6) throw SectionedText.Error(section.Line, "starts a profile with settings missing");
            return new Profile { Name = name, Settings = color.ToSettings() };
        }
    }
}
