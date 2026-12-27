using System;
using System.Globalization;
using System.Text;

namespace GammaNut.Core
{
    public enum PluginCommand
    {
        Switch,
        Back,
        Next
    }

    /// <summary>
    /// The language between GammaNut and its stream deck plugin: one line per message, fields split by tabs.
    /// GammaNut sends the whole state whenever it changes. The plugin can ask for three things, none of which
    /// can create, edit, read or delete anything beyond choosing among the user's own profiles.
    ///
    ///   to the plugin:   STATE  2  active-slot  { slot  name  key-text  key-image }...
    ///   from the plugin: SWITCH slot   |   BACK   |   NEXT
    ///
    /// Slot 0 is the NVIDIA defaults and always comes first. A key image is a PNG in base64, drawn by GammaNut and
    /// ready to show. Names and texts cannot hold tabs or line breaks, so nothing needs escaping.
    /// </summary>
    public static class PluginProtocol
    {
        public const int MaxLineLength = 32;
        public const string DefaultsName = "NVIDIA defaults";
        private const string Version = "2";

        /// <param name="drawKey">Returns the key image of a profile, or of the NVIDIA defaults for null, as it looks now.</param>
        public static string Describe(AppState state, Func<Profile, string> drawKey)
        {
            StringBuilder line = new StringBuilder("STATE\t" + Version + "\t" + Text(state.ActiveSlot));
            AddKey(line, 0, DefaultsName, DefaultsName, drawKey(null));
            foreach (Profile profile in state.Configured)
            {
                string name = Profile.CleanName(profile.Name);
                AddKey(line, profile.Slot, name, profile.KeyText == null ? name : Profile.CleanName(profile.KeyText), drawKey(profile));
            }
            return line.Append('\n').ToString();
        }

        private static void AddKey(StringBuilder line, int slot, string name, string text, string image)
        {
            line.Append('\t').Append(Text(slot)).Append('\t').Append(name).Append('\t').Append(text).Append('\t').Append(image);
        }

        /// <summary>Accepts exactly the three commands. Returns false for anything else.</summary>
        public static bool TryRead(string line, out PluginCommand command, out int slot)
        {
            command = PluginCommand.Switch;
            slot = 0;
            if (line == "BACK")
            {
                command = PluginCommand.Back;
                return true;
            }
            if (line == "NEXT")
            {
                command = PluginCommand.Next;
                return true;
            }
            const string prefix = "SWITCH ";
            return line.StartsWith(prefix, StringComparison.Ordinal)
                && int.TryParse(line.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out slot)
                && slot <= ProfileStore.SlotCount;
        }

        private static string Text(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
