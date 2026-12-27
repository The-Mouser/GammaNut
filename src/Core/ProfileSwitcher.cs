using System;
using System.Collections.Generic;

namespace GammaNut.Core
{
    /// <summary>
    /// Decides which settings go to which monitor. It knows nothing about windows, files or NVAPI, so the
    /// interface can be redesigned without touching it.
    /// </summary>
    public sealed class ProfileSwitcher
    {
        /// <summary>
        /// How many checks in a row may find a repair undone. Another program is then setting its own colors all
        /// the time, and taking turns with it would only make the screen flicker and keep the driver busy.
        /// </summary>
        public const int MaxRepairsInARow = 5;

        private readonly IDisplayDriver driver;
        private readonly AppState state;
        private int repairsInARow;

        public ProfileSwitcher(IDisplayDriver driver, AppState state)
        {
            this.driver = driver;
            this.state = state;
        }

        /// <summary>Raised after the active profile changes.</summary>
        public event EventHandler Changed;

        /// <summary>Shows a profile on the monitors it covers. Every other monitor stays as it is.</summary>
        public ApplyProblems Activate(int slot)
        {
            Profile profile = state.Get(slot);
            if (profile == null) return ApplyProblems.None;

            Layout next = state.Current.Clone();
            next.ActiveSlot = slot;
            ApplyProblems problems = ApplyProblems.None;
            bool found = false;
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                if (!profile.Covers(display.Id)) continue;
                found = true;
                next.Slots[display.Id] = slot;
                problems |= driver.Apply(display, profile.Settings);
            }
            if (!found) return ApplyProblems.NoDisplay;
            MoveTo(next);
            return problems;
        }

        /// <summary>
        /// Points a profile at other monitors and shows it there at once. Monitors that it no longer covers go
        /// back to the driver defaults.
        /// </summary>
        public ApplyProblems MoveToDisplays(int slot, IList<string> displayIds)
        {
            Profile profile = state.Get(slot);
            if (profile == null) return ApplyProblems.None;
            profile.DisplayIds = displayIds;
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                if (profile.Covers(display.Id)) continue;
                if (Shows(state.Previous, display, slot)) state.Previous.Slots.Remove(display.Id);
                if (!Shows(state.Current, display, slot)) continue;
                driver.Apply(display, ColorSettings.Default);
                state.Current.Slots.Remove(display.Id);
            }
            return Activate(slot);
        }

        /// <summary>
        /// Undoes the last switch on every monitor it touched. With only one profile in use, that is the driver
        /// defaults, so the same key turns the profile off and on.
        /// </summary>
        public ApplyProblems SwitchBack()
        {
            Layout target = state.Previous.Clone();
            ApplyProblems problems = ApplyProblems.None;
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                int before, after;
                bool changedNow = state.Current.Slots.TryGetValue(display.Id, out before);
                bool changedThen = target.Slots.TryGetValue(display.Id, out after);
                if (!changedNow && !changedThen) continue;
                problems |= driver.Apply(display, changedThen ? state.Get(after).Settings : ColorSettings.Default);
            }
            MoveTo(target);
            return problems;
        }

        public ApplyProblems ActivateNext()
        {
            List<Profile> profiles = state.Configured;
            if (profiles.Count == 0) return ApplyProblems.None;
            foreach (Profile profile in profiles)
            {
                if (profile.Slot > state.ActiveSlot) return Activate(profile.Slot);
            }
            return Activate(profiles[0].Slot);
        }

        /// <summary>Resets the monitors that GammaNut changed, or every monitor when it has changed none.</summary>
        public ApplyProblems ApplyDefaults()
        {
            ApplyProblems problems = ApplyProblems.None;
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                if (state.Current.Slots.Count == 0 || state.Current.Slots.ContainsKey(display.Id))
                {
                    problems |= driver.Apply(display, ColorSettings.Default);
                }
            }
            MoveTo(new Layout());
            return problems;
        }

        /// <summary>Deletes a profile. Monitors that were showing it go back to the driver defaults.</summary>
        public void Delete(int slot)
        {
            if (state.Get(slot) == null) return;
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                if (Shows(state.Current, display, slot)) driver.Apply(display, ColorSettings.Default);
            }
            state.Clear(slot);
            OnChanged();
        }

        /// <summary>Puts every monitor back to its profile, after sleep, a resolution change or a sign-in.</summary>
        public void Reapply()
        {
            foreach (KeyValuePair<DisplayInfo, ColorSettings> pair in Expected()) driver.Apply(pair.Key, pair.Value);
        }

        /// <summary>
        /// Repairs only the monitors that another program has changed. Returns how many there were. It gives way
        /// to a program that keeps changing them back, until the next switch.
        /// </summary>
        public int RepairIfChanged()
        {
            if (repairsInARow >= MaxRepairsInARow) return 0;
            int repaired = 0;
            foreach (KeyValuePair<DisplayInfo, ColorSettings> pair in Expected())
            {
                if (driver.IsApplied(pair.Key, pair.Value)) continue;
                driver.Apply(pair.Key, pair.Value);
                repaired++;
            }
            repairsInARow = repaired == 0 ? 0 : repairsInARow + 1;
            return repaired;
        }

        private List<KeyValuePair<DisplayInfo, ColorSettings>> Expected()
        {
            List<KeyValuePair<DisplayInfo, ColorSettings>> expected = new List<KeyValuePair<DisplayInfo, ColorSettings>>();
            Profile active = state.Get(state.ActiveSlot);
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                int slot;
                if (!state.Current.Slots.TryGetValue(display.Id, out slot))
                {
                    // A monitor plugged in later joins the active profile when that profile covers it.
                    if (active == null || !active.Covers(display.Id)) continue;
                    slot = active.Slot;
                    state.Current.Slots[display.Id] = slot;
                }
                expected.Add(new KeyValuePair<DisplayInfo, ColorSettings>(display, state.Get(slot).Settings));
            }
            return expected;
        }

        private static bool Shows(Layout layout, DisplayInfo display, int slot)
        {
            int shown;
            return layout.Slots.TryGetValue(display.Id, out shown) && shown == slot;
        }

        private void MoveTo(Layout next)
        {
            // Re-applying the active profile, as every slider move does, is not a switch to go back from.
            if (next.ActiveSlot != state.ActiveSlot) state.Previous = state.Current;
            state.Current = next;
            repairsInARow = 0;
            OnChanged();
        }

        private void OnChanged()
        {
            EventHandler handler = Changed;
            if (handler != null) handler(this, EventArgs.Empty);
        }
    }
}
