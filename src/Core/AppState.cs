using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GammaNut.Core
{
    /// <summary>What a window button does. In the tray, the hotkeys keep working.</summary>
    public enum WindowAction
    {
        Tray,
        Exit,
        Taskbar
    }

    /// <summary>Everything the app remembers: the ten slots, the options and what is currently applied.</summary>
    public sealed class AppState
    {
        private readonly Profile[] slots = new Profile[ProfileStore.SlotCount + 1];

        /// <summary>What is showing now, and what was showing before the last switch.</summary>
        public Layout Current = new Layout();
        public Layout Previous = new Layout();

        public bool ApplyAtStart = true;
        public bool KeepApplied;
        public bool ShowNameOnSwitch = true;
        public WindowAction OnMinimize = WindowAction.Tray;
        public WindowAction OnClose = WindowAction.Tray;

        /// <summary>True once the user has been told that the app is still running in the tray.</summary>
        public bool TrayExplained;

        public Hotkey SwitchBackHotkey = Hotkey.Parse("Ctrl+Alt+Z");
        public Hotkey NextHotkey = Hotkey.None;
        public Hotkey DefaultsHotkey = Hotkey.Parse("Ctrl+Alt+Backspace");

        public int ActiveSlot
        {
            get { return Current.ActiveSlot; }
        }

        public Profile Get(int slot)
        {
            return slot >= 1 && slot <= ProfileStore.SlotCount ? slots[slot] : null;
        }

        /// <summary>Only the slots that have been set up, in slot order.</summary>
        public List<Profile> Configured
        {
            get
            {
                List<Profile> list = new List<Profile>();
                for (int slot = 1; slot <= ProfileStore.SlotCount; slot++)
                {
                    if (slots[slot] != null) list.Add(slots[slot]);
                }
                return list;
            }
        }

        /// <summary>The colors that the monitors show, or are about to.</summary>
        public List<ColorSettings> OnScreen
        {
            get
            {
                List<ColorSettings> colors = new List<ColorSettings>();
                foreach (int slot in Current.Slots.Values) colors.Add(slots[slot].Shown);
                return colors;
            }
        }

        public int FreeSlots
        {
            get { return ProfileStore.SlotCount - Configured.Count; }
        }

        /// <summary>The lowest empty slot, or 0 when all ten are in use.</summary>
        public int FirstFreeSlot
        {
            get
            {
                for (int slot = 1; slot <= ProfileStore.SlotCount; slot++)
                {
                    if (slots[slot] == null) return slot;
                }
                return 0;
            }
        }

        public void Put(Profile profile)
        {
            if (profile.Slot < 1 || profile.Slot > ProfileStore.SlotCount) throw new ArgumentOutOfRangeException("profile");
            slots[profile.Slot] = profile;
        }

        public void Clear(int slot)
        {
            if (Get(slot) == null) return;
            slots[slot] = null;
            Current.Forget(slot);
            Previous.Forget(slot);
        }

        /// <summary>Adds imported profiles to empty slots. Existing profiles are never touched.</summary>
        public int AddToFreeSlots(IEnumerable<Profile> profiles)
        {
            int added = 0;
            foreach (Profile source in profiles)
            {
                int slot = FirstFreeSlot;
                if (slot == 0) break;
                Profile profile = source.Clone();
                profile.Slot = slot;
                profile.Hotkey = SuggestHotkey(slot);
                Put(profile);
                added++;
            }
            return added;
        }

        /// <summary>Ctrl+Alt plus the slot's digit (0 for slot 10), or none when that is already taken.</summary>
        public Hotkey SuggestHotkey(int slot)
        {
            Hotkey hotkey = Hotkey.Parse("Ctrl+Alt+" + (slot % 10).ToString(CultureInfo.InvariantCulture));
            return DescribeOwner(hotkey, slot) == null ? hotkey : Hotkey.None;
        }

        /// <summary>Who already uses a hotkey, ignoring one slot, or null when it is free.</summary>
        public string DescribeOwner(Hotkey hotkey, int ignoredSlot)
        {
            if (hotkey.IsEmpty) return null;
            foreach (Profile profile in Configured)
            {
                if (profile.Slot != ignoredSlot && profile.Hotkey.Equals(hotkey)) return "the profile \"" + profile.Name + "\"";
            }
            if (SwitchBackHotkey.Equals(hotkey)) return "Switch back";
            if (NextHotkey.Equals(hotkey)) return "Next profile";
            if (DefaultsHotkey.Equals(hotkey)) return "NVIDIA defaults";
            return null;
        }

        public string ToText()
        {
            StringBuilder output = new StringBuilder();
            output.Append("# GammaNut settings. Close GammaNut before you edit this file.\r\n[Options]\r\n");
            ColorText.Line(output, "ApplyAtStart", ApplyAtStart ? "Yes" : "No");
            ColorText.Line(output, "KeepApplied", KeepApplied ? "Yes" : "No");
            ColorText.Line(output, "ShowNameOnSwitch", ShowNameOnSwitch ? "Yes" : "No");
            ColorText.Line(output, "OnMinimize", OnMinimize.ToString());
            ColorText.Line(output, "OnClose", OnClose.ToString());
            ColorText.Line(output, "TrayExplained", TrayExplained ? "Yes" : "No");
            ColorText.Line(output, "SwitchBackHotkey", SwitchBackHotkey.ToString());
            ColorText.Line(output, "NextHotkey", NextHotkey.ToString());
            ColorText.Line(output, "DefaultsHotkey", DefaultsHotkey.ToString());
            foreach (Profile profile in Configured)
            {
                output.Append("\r\n[Slot]\r\n");
                ColorText.Line(output, "Number", Text(profile.Slot));
                ColorText.Line(output, "Name", profile.Name);
                ColorText.Line(output, "Hotkey", profile.Hotkey.ToString());
                foreach (string id in profile.DisplayIds) ColorText.Line(output, "Display", id);
                ColorText.Line(output, "KeyIcon", profile.KeyIcon);
                if (profile.KeyText != null) ColorText.Line(output, "KeyText", profile.KeyText);
                ColorText.Write(output, profile.Settings);
            }
            WriteLayout(output, "Current", Current);
            WriteLayout(output, "Previous", Previous);
            return output.ToString();
        }

        /// <summary>One line per monitor, slot first, because a monitor's path may itself hold "=" or spaces.</summary>
        private static void WriteLayout(StringBuilder output, string heading, Layout layout)
        {
            output.Append("\r\n[").Append(heading).Append("]\r\n");
            ColorText.Line(output, "ActiveSlot", Text(layout.ActiveSlot));
            foreach (KeyValuePair<string, int> pair in layout.Slots)
            {
                ColorText.Line(output, "Shows", Text(pair.Value) + " " + pair.Key);
            }
        }

        /// <summary>
        /// Reads the user's own settings file. Unlike an import, a damaged line only costs that line's
        /// setting, or that profile, so that one bad edit does not lose the other nine.
        /// </summary>
        public static AppState FromText(string text)
        {
            AppState state = new AppState();
            List<TextSection> sections = SectionedText.Parse(text);
            foreach (TextSection section in sections)
            {
                if (section.Name == "Options") state.ReadOptions(section);
                else if (section.Name == "Slot") state.ReadSlot(section);
            }
            foreach (TextSection section in sections)
            {
                if (section.Name == "Current") state.Current = state.ReadLayout(section);
                else if (section.Name == "Previous") state.Previous = state.ReadLayout(section);
            }
            return state;
        }

        private void ReadOptions(TextSection section)
        {
            foreach (TextEntry entry in section.Entries)
            {
                switch (entry.Key)
                {
                    case "ApplyAtStart": ApplyAtStart = entry.Value == "Yes"; break;
                    case "KeepApplied": KeepApplied = entry.Value == "Yes"; break;
                    case "ShowNameOnSwitch": ShowNameOnSwitch = entry.Value == "Yes"; break;
                    case "OnMinimize": OnMinimize = ReadAction(entry.Value); break;
                    case "OnClose": OnClose = ReadAction(entry.Value); break;
                    case "TrayExplained": TrayExplained = entry.Value == "Yes"; break;
                    case "SwitchBackHotkey": SwitchBackHotkey = Hotkey.Parse(entry.Value); break;
                    case "NextHotkey": NextHotkey = Hotkey.Parse(entry.Value); break;
                    case "DefaultsHotkey": DefaultsHotkey = Hotkey.Parse(entry.Value); break;
                }
            }
        }

        private void ReadSlot(TextSection section)
        {
            Profile profile = new Profile();
            ColorText color = new ColorText();
            List<string> displays = new List<string>();
            foreach (TextEntry entry in section.Entries)
            {
                switch (entry.Key)
                {
                    case "Number": profile.Slot = SlotNumber(entry.Value); break;
                    case "Name": profile.Name = Profile.CleanName(entry.Value); break;
                    case "Hotkey": profile.Hotkey = Hotkey.Parse(entry.Value); break;
                    case "KeyIcon": profile.KeyIcon = KeyIcons.Clean(entry.Value); break;
                    case "KeyText": profile.KeyText = Profile.CleanName(entry.Value); break;
                    case "Display": if (entry.Value.Length > 0) displays.Add(entry.Value); break;
                    default:
                        try { color.TryRead(entry); }
                        catch (ProfileFormatException) { }
                        break;
                }
            }
            if (profile.Slot == 0 || Get(profile.Slot) != null) return;
            if (profile.Name.Length == 0) profile.Name = "Profile " + Text(profile.Slot);
            profile.Settings = color.ToSettings();
            profile.DisplayIds = displays;
            Put(profile);
        }

        private Layout ReadLayout(TextSection section)
        {
            Layout layout = new Layout();
            foreach (TextEntry entry in section.Entries)
            {
                if (entry.Key == "ActiveSlot")
                {
                    int active = SlotNumber(entry.Value);
                    if (Get(active) != null) layout.ActiveSlot = active;
                }
                else if (entry.Key == "Shows")
                {
                    int space = entry.Value.IndexOf(' ');
                    int slot = space < 0 ? 0 : SlotNumber(entry.Value.Substring(0, space));
                    if (Get(slot) != null) layout.Slots[entry.Value.Substring(space + 1)] = slot;
                }
            }
            return layout;
        }

        private static WindowAction ReadAction(string text)
        {
            if (text == "Exit") return WindowAction.Exit;
            return text == "Taskbar" ? WindowAction.Taskbar : WindowAction.Tray;
        }

        private static int SlotNumber(string text)
        {
            int slot;
            bool valid = int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out slot);
            return valid && slot <= ProfileStore.SlotCount ? slot : 0;
        }

        private static string Text(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
