using System;
using System.Collections.Generic;

namespace GammaNut.Core
{
    [Flags]
    public enum HotkeyModifiers
    {
        None = 0,
        // Values match MOD_ALT, MOD_CONTROL, MOD_SHIFT and MOD_WIN.
        Alt = 1,
        Control = 2,
        Shift = 4,
        Win = 8
    }

    /// <summary>A key combination. The empty value means "no hotkey".</summary>
    public struct Hotkey : IEquatable<Hotkey>
    {
        public static readonly Hotkey None = new Hotkey();

        public readonly HotkeyModifiers Modifiers;
        public readonly int KeyCode;

        private static readonly Dictionary<int, string> NamesByCode = new Dictionary<int, string>();
        private static readonly Dictionary<string, int> CodesByName =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        static Hotkey()
        {
            for (int i = 0; i < 10; i++) Add(0x30 + i, ((char)('0' + i)).ToString());
            for (int i = 0; i < 26; i++) Add(0x41 + i, ((char)('A' + i)).ToString());
            for (int i = 0; i < 10; i++) Add(0x60 + i, "Num" + i);
            for (int i = 0; i < 24; i++) Add(0x70 + i, "F" + (i + 1));
            Add(0x08, "Backspace");
            Add(0x0D, "Enter");
            Add(0x13, "Pause");
            Add(0x1B, "Escape");
            Add(0x20, "Space");
            Add(0x21, "PageUp");
            Add(0x22, "PageDown");
            Add(0x23, "End");
            Add(0x24, "Home");
            Add(0x25, "Left");
            Add(0x26, "Up");
            Add(0x27, "Right");
            Add(0x28, "Down");
            Add(0x2D, "Insert");
            Add(0x2E, "Delete");
            Add(0x6A, "NumMultiply");
            Add(0x6B, "NumAdd");
            Add(0x6D, "NumSubtract");
            Add(0x6E, "NumDecimal");
            Add(0x6F, "NumDivide");
            Add(0x91, "ScrollLock");
            // Punctuation keys carry the names of a US keyboard. Other layouts print something else on them.
            Add(0xBA, "Semicolon");
            Add(0xBB, "Equals");
            Add(0xBC, "Comma");
            Add(0xBD, "Minus");
            Add(0xBE, "Period");
            Add(0xBF, "Slash");
            Add(0xC0, "Backquote");
            Add(0xDB, "LeftBracket");
            Add(0xDC, "Backslash");
            Add(0xDD, "RightBracket");
            Add(0xDE, "Quote");
        }

        public Hotkey(HotkeyModifiers modifiers, int keyCode)
        {
            Modifiers = modifiers;
            KeyCode = keyCode;
        }

        public bool IsEmpty
        {
            get { return KeyCode == 0; }
        }

        /// <summary>
        /// True for any key with Ctrl, Alt or Win, and for any key that types nothing, on its own: F1 to F24,
        /// the number pad, Insert, Home and so on. That covers stream decks and macro pads. A bare letter is
        /// the one thing refused, because a global hotkey takes the key away from every other program.
        /// </summary>
        public bool IsAllowed
        {
            get
            {
                if (!NamesByCode.ContainsKey(KeyCode)) return false;
                // Windows keeps Ctrl+Alt+Delete for itself, and plain F12 for debuggers.
                if (KeyCode == 0x2E && Modifiers == (HotkeyModifiers.Control | HotkeyModifiers.Alt)) return false;
                if (KeyCode == 0x7B && Modifiers == HotkeyModifiers.None) return false;
                return (Modifiers & ~HotkeyModifiers.Shift) != 0 || !IsTypingKey(KeyCode);
            }
        }

        private static bool IsTypingKey(int code)
        {
            return code == 0x08 || code == 0x0D || code == 0x1B || code == 0x20
                || (code >= 0x30 && code <= 0x5A)
                || code >= 0xBA;
        }

        public override string ToString()
        {
            string name;
            if (!NamesByCode.TryGetValue(KeyCode, out name)) return "";
            string prefix = "";
            if ((Modifiers & HotkeyModifiers.Win) != 0) prefix += "Win+";
            if ((Modifiers & HotkeyModifiers.Control) != 0) prefix += "Ctrl+";
            if ((Modifiers & HotkeyModifiers.Alt) != 0) prefix += "Alt+";
            if ((Modifiers & HotkeyModifiers.Shift) != 0) prefix += "Shift+";
            return prefix + name;
        }

        /// <summary>Reads the ToString form. Anything unknown or not allowed gives the empty hotkey.</summary>
        public static Hotkey Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return None;
            HotkeyModifiers modifiers = HotkeyModifiers.None;
            string[] parts = text.Split('+');
            for (int i = 0; i < parts.Length - 1; i++)
            {
                switch (parts[i].Trim().ToUpperInvariant())
                {
                    case "CTRL": modifiers |= HotkeyModifiers.Control; break;
                    case "ALT": modifiers |= HotkeyModifiers.Alt; break;
                    case "SHIFT": modifiers |= HotkeyModifiers.Shift; break;
                    case "WIN": modifiers |= HotkeyModifiers.Win; break;
                    default: return None;
                }
            }
            int code;
            if (!CodesByName.TryGetValue(parts[parts.Length - 1].Trim(), out code)) return None;
            Hotkey hotkey = new Hotkey(modifiers, code);
            return hotkey.IsAllowed ? hotkey : None;
        }

        public bool Equals(Hotkey other)
        {
            return Modifiers == other.Modifiers && KeyCode == other.KeyCode;
        }

        public override bool Equals(object obj)
        {
            return obj is Hotkey && Equals((Hotkey)obj);
        }

        public override int GetHashCode()
        {
            return ((int)Modifiers << 16) | KeyCode;
        }

        private static void Add(int code, string name)
        {
            NamesByCode.Add(code, name);
            CodesByName.Add(name, code);
        }
    }
}
