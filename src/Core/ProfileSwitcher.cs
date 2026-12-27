using System;
using System.Collections.Generic;

namespace GammaNut.Core
{
    /// <summary>
    /// Decides which settings go to which monitor. A switch only changes the state and notes which monitors
    /// are now out of date. <see cref="Flush"/> then brings those up to date, so ten switches in a row cost the
    /// driver one update, and a switch can wait until the monitors are ready. This class knows nothing about
    /// windows, files or NVAPI, so the interface can be redesigned without touching it.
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

        /// <summary>Monitors that are out of date, and whether that includes the curve.</summary>
        private readonly Dictionary<string, bool> outdated = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> refusedCurves = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private int repairsInARow;

        public ProfileSwitcher(IDisplayDriver driver, AppState state)
        {
            this.driver = driver;
            this.state = state;
        }

        public bool HasWork
        {
            get { return outdated.Count > 0; }
        }

        /// <summary>Writes the current settings to every monitor that is out of date.</summary>
        public ApplyProblems Flush()
        {
            Dictionary<string, bool> work = new Dictionary<string, bool>(outdated, outdated.Comparer);
            // Cleared first, so a driver call that throws is not tried again and again.
            outdated.Clear();
            ApplyProblems problems = ApplyProblems.None;
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                bool curve;
                if (!work.TryGetValue(display.Id, out curve)) continue;
                int slot;
                bool showsProfile = state.Current.Slots.TryGetValue(display.Id, out slot);
                ApplyProblems found = driver.Apply(display, showsProfile ? state.Get(slot).Shown : ColorSettings.Default, curve);
                if (curve && (found & ApplyProblems.CurveRefused) == 0) refusedCurves.Remove(display.Id);
                if ((found & ApplyProblems.CurveRefused) != 0) refusedCurves.Add(display.Id);
                if (refusedCurves.Contains(display.Id)) found |= ApplyProblems.CurveRefused;
                problems |= found;
            }
            return problems;
        }

        /// <summary>
        /// Shows a profile on the monitors it covers. Every other monitor stays as it is. Returns false, and
        /// changes nothing, when none of its monitors is connected.
        /// </summary>
        public bool Activate(int slot)
        {
            Profile profile = state.Get(slot);
            if (profile == null) return true;

            Layout next = state.Current.Clone();
            next.ActiveSlot = slot;
            bool found = false;
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                if (!profile.Covers(display.Id)) continue;
                found = true;
                next.Slots[display.Id] = slot;
                outdated[display.Id] = true;
            }
            if (found) MoveTo(next);
            return found;
        }

        /// <summary>
        /// Shows changes to the active profile without applying them. Returns false when none of its monitors is
        /// connected.
        /// </summary>
        public bool Preview(ColorSettings settings)
        {
            Profile profile = state.Get(state.ActiveSlot);
            return profile == null || Preview(profile, settings);
        }

        /// <summary>Puts a profile back to its applied settings.</summary>
        public void DropPreview(int slot)
        {
            Profile profile = state.Get(slot);
            if (profile != null && profile.Preview != null) Preview(profile, profile.Settings);
        }

        private bool Preview(Profile profile, ColorSettings settings)
        {
            bool curve = !profile.Shown.HasSameCurve(settings);
            profile.Preview = settings.Equals(profile.Settings) ? null : settings;
            bool found = false;
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                if (!Shows(state.Current, display, profile.Slot)) continue;
                found = true;
                bool curveToo;
                outdated.TryGetValue(display.Id, out curveToo);
                outdated[display.Id] = curve || curveToo;
            }
            return found;
        }

        /// <summary>
        /// Points a profile at other monitors and shows it there at once. Monitors that it no longer covers go
        /// back to the driver defaults.
        /// </summary>
        public bool MoveToDisplays(int slot, IList<string> displayIds)
        {
            Profile profile = state.Get(slot);
            if (profile == null) return true;
            profile.DisplayIds = displayIds;
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                if (profile.Covers(display.Id)) continue;
                if (Shows(state.Previous, display, slot)) state.Previous.Slots.Remove(display.Id);
                if (!Shows(state.Current, display, slot)) continue;
                state.Current.Slots.Remove(display.Id);
                outdated[display.Id] = true;
            }
            return Activate(slot);
        }

        /// <summary>
        /// Undoes the last switch on every monitor it touched. With only one profile in use, that is the driver
        /// defaults, so the same key turns the profile off and on.
        /// </summary>
        public bool SwitchBack()
        {
            Layout target = state.Previous.Clone();
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                if (state.Current.Slots.ContainsKey(display.Id) || target.Slots.ContainsKey(display.Id)) outdated[display.Id] = true;
            }
            MoveTo(target);
            return true;
        }

        public bool ActivateNext()
        {
            List<Profile> profiles = state.Configured;
            if (profiles.Count == 0) return true;
            foreach (Profile profile in profiles)
            {
                if (profile.Slot > state.ActiveSlot) return Activate(profile.Slot);
            }
            return Activate(profiles[0].Slot);
        }

        /// <summary>Resets the monitors that GammaNut changed, or every monitor when it has changed none.</summary>
        public bool ApplyDefaults()
        {
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                if (state.Current.Slots.Count == 0 || state.Current.Slots.ContainsKey(display.Id)) outdated[display.Id] = true;
            }
            MoveTo(new Layout());
            return true;
        }

        /// <summary>Deletes a profile. Monitors that were showing it go back to the driver defaults.</summary>
        public void Delete(int slot)
        {
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                if (Shows(state.Current, display, slot)) outdated[display.Id] = true;
            }
            state.Clear(slot);
        }

        /// <summary>Puts every monitor back to its profile, after sleep, a resolution change or a sign-in.</summary>
        public void Reapply()
        {
            foreach (DisplayInfo display in ShowingAProfile()) outdated[display.Id] = true;
        }

        /// <summary>
        /// Looks for monitors whose curve another program has changed. Returns how many need repair. It gives
        /// way to a program that keeps changing them back, until the next switch.
        /// </summary>
        public int RepairIfChanged()
        {
            if (repairsInARow >= MaxRepairsInARow) return 0;
            int changed = 0;
            foreach (DisplayInfo display in ShowingAProfile())
            {
                if (driver.HasCurve(display, state.Get(state.Current.Slots[display.Id]).Shown)) continue;
                outdated[display.Id] = true;
                changed++;
            }
            repairsInARow = changed == 0 ? 0 : repairsInARow + 1;
            return changed;
        }

        private List<DisplayInfo> ShowingAProfile()
        {
            List<DisplayInfo> showing = new List<DisplayInfo>();
            Profile active = state.Get(state.ActiveSlot);
            foreach (DisplayInfo display in driver.GetDisplays())
            {
                if (!state.Current.Slots.ContainsKey(display.Id))
                {
                    // A monitor plugged in later joins the active profile when that profile covers it.
                    if (active == null || !active.Covers(display.Id)) continue;
                    state.Current.Slots[display.Id] = active.Slot;
                }
                showing.Add(display);
            }
            return showing;
        }

        private static bool Shows(Layout layout, DisplayInfo display, int slot)
        {
            int shown;
            return layout.Slots.TryGetValue(display.Id, out shown) && shown == slot;
        }

        private void MoveTo(Layout next)
        {
            // Choosing the active profile again is not a switch to go back from.
            if (next.ActiveSlot != state.ActiveSlot) state.Previous = state.Current;
            state.Current = next;
            repairsInARow = 0;
        }
    }
}
