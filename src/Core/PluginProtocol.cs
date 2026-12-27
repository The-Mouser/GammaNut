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
    ///   to the plugin:   STATE  1  active-slot  { slot  name  curve }...
    ///   from the plugin: SWITCH slot   |   BACK   |   NEXT
    ///
    /// Slot 0 is the NVIDIA defaults. A curve is 17 heights from 0 to 100, or three such lists split by "/"
    /// when red, green and blue differ. Names cannot hold tabs or line breaks, so nothing needs escaping.
    /// </summary>
    public static class PluginProtocol
    {
        public const int MaxLineLength = 32;
        private const string Version = "1";
        private const int CurvePoints = 17;

        public static string Describe(AppState state)
        {
            StringBuilder line = new StringBuilder("STATE\t" + Version + "\t" + Text(state.ActiveSlot));
            foreach (Profile profile in state.Configured)
            {
                line.Append('\t').Append(Text(profile.Slot));
                line.Append('\t').Append(Profile.CleanName(profile.Name));
                line.Append('\t').Append(Curve(profile.Settings.Red));
                if (profile.Settings.ChannelsMatch) continue;
                line.Append('/').Append(Curve(profile.Settings.Green));
                line.Append('/').Append(Curve(profile.Settings.Blue));
            }
            return line.Append('\n').ToString();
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
            return line.StartsWith(prefix, System.StringComparison.Ordinal)
                && int.TryParse(line.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out slot)
                && slot <= ProfileStore.SlotCount;
        }

        private static string Curve(ChannelSettings channel)
        {
            ushort[] curve = GammaCurve.Build(channel);
            StringBuilder text = new StringBuilder();
            for (int i = 0; i < CurvePoints; i++)
            {
                if (i > 0) text.Append(',');
                int index = i * (GammaCurve.Points - 1) / (CurvePoints - 1);
                text.Append(Text((curve[index] * 100 + ushort.MaxValue / 2) / ushort.MaxValue));
            }
            return text.ToString();
        }

        private static string Text(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
