using System;
using System.Collections.Generic;

namespace GammaNut.Core
{
    /// <summary>
    /// What is showing where: the profile switched to last, and the slot that each changed monitor has. With
    /// several monitors these differ, for example when one profile covers the game monitor and another the
    /// chat monitor.
    /// </summary>
    public sealed class Layout
    {
        /// <summary>The slot in use, or 0 for the NVIDIA defaults.</summary>
        public int ActiveSlot;

        /// <summary>Monitor to slot. A monitor that is absent has not been changed.</summary>
        public readonly Dictionary<string, int> Slots = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public Layout Clone()
        {
            Layout copy = new Layout { ActiveSlot = ActiveSlot };
            foreach (KeyValuePair<string, int> pair in Slots) copy.Slots.Add(pair.Key, pair.Value);
            return copy;
        }

        public void Forget(int slot)
        {
            if (ActiveSlot == slot) ActiveSlot = 0;
            foreach (string id in new List<string>(Slots.Keys))
            {
                if (Slots[id] == slot) Slots.Remove(id);
            }
        }
    }
}
