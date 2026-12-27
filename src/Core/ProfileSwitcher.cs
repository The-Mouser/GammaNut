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
        private readonly IDisplayDriver driver;
        private readonly AppState state;

        public ProfileSwitcher(IDisplayDriver driver, AppState state)
        {
            this.driver = driver;
            this.state = state;
        }

        /// <summary>Raised after the active profile changes.</summary>
        public event EventHandler Changed;

        public ApplyProblems Activate(int slot)
        {
            Profile profile = state.Get(slot);
            if (profile == null) return ApplyProblems.None;

            List<DisplayInfo> targets = Targets(profile.DisplayId);
            if (targets.Count == 0) return ApplyProblems.NoDisplay;

            ApplyProblems problems = ApplyProblems.None;
            foreach (DisplayInfo display in targets)
            {
                problems |= driver.Apply(display, profile.Settings);
                state.Assignments[display.Id] = slot;
            }
            SetActive(slot);
            return problems;
        }

        /// <summary>
        /// Points a profile at another monitor (or all of them) and shows it there at once. Monitors that
        /// the profile no longer covers go back to the driver defaults.
        /// </summary>
        public ApplyProblems MoveToDisplay(int slot, string displayId)
        {
            Profile profile = state.Get(slot);
            if (profile == null) return ApplyProblems.None;
            profile.DisplayId = displayId;
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                int shown;
                bool covered = displayId.Length == 0 || SameId(display.Id, displayId);
                if (covered || !state.Assignments.TryGetValue(display.Id, out shown) || shown != slot) continue;
                driver.Apply(display, ColorSettings.Default);
                state.Assignments.Remove(display.Id);
            }
            return Activate(slot);
        }

        /// <summary>
        /// Returns to whatever was showing before the last switch. With only one profile in use, that is the
        /// driver defaults, so the same key turns the profile off and on.
        /// </summary>
        public ApplyProblems SwitchBack()
        {
            return state.Get(state.PreviousSlot) != null ? Activate(state.PreviousSlot) : ApplyDefaults();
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
                if (state.Assignments.Count == 0 || state.Assignments.ContainsKey(display.Id))
                {
                    problems |= driver.Apply(display, ColorSettings.Default);
                }
            }
            state.Assignments.Clear();
            SetActive(0);
            return problems;
        }

        public void Delete(int slot)
        {
            if (state.Get(slot) == null) return;
            if (state.ActiveSlot == slot) ApplyDefaults();
            state.Clear(slot);
            OnChanged();
        }

        /// <summary>Puts every monitor back to its profile, after sleep, a resolution change or a sign-in.</summary>
        public void Reapply()
        {
            foreach (KeyValuePair<DisplayInfo, ColorSettings> pair in Expected()) driver.Apply(pair.Key, pair.Value);
        }

        /// <summary>Repairs only the monitors that another program has changed. Returns how many there were.</summary>
        public int RepairIfChanged()
        {
            int repaired = 0;
            foreach (KeyValuePair<DisplayInfo, ColorSettings> pair in Expected())
            {
                if (driver.IsApplied(pair.Key, pair.Value)) continue;
                driver.Apply(pair.Key, pair.Value);
                repaired++;
            }
            return repaired;
        }

        private List<KeyValuePair<DisplayInfo, ColorSettings>> Expected()
        {
            List<KeyValuePair<DisplayInfo, ColorSettings>> expected = new List<KeyValuePair<DisplayInfo, ColorSettings>>();
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                int slot;
                if (!state.Assignments.TryGetValue(display.Id, out slot))
                {
                    // A monitor plugged in later joins the active profile when that profile covers all monitors.
                    slot = state.ActiveSlot;
                    if (state.Get(slot) == null || state.Get(slot).DisplayId.Length > 0) continue;
                    state.Assignments[display.Id] = slot;
                }
                Profile profile = state.Get(slot);
                if (profile != null) expected.Add(new KeyValuePair<DisplayInfo, ColorSettings>(display, profile.Settings));
            }
            return expected;
        }

        private List<DisplayInfo> Targets(string displayId)
        {
            List<DisplayInfo> targets = new List<DisplayInfo>();
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                if (string.IsNullOrEmpty(displayId) || SameId(display.Id, displayId)) targets.Add(display);
            }
            return targets;
        }

        private void SetActive(int slot)
        {
            if (state.ActiveSlot != slot)
            {
                state.PreviousSlot = state.ActiveSlot;
                state.ActiveSlot = slot;
            }
            OnChanged();
        }

        private static bool SameId(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private void OnChanged()
        {
            EventHandler handler = Changed;
            if (handler != null) handler(this, EventArgs.Empty);
        }
    }
}
