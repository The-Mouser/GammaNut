using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using GammaNut.Core;

namespace GammaNut.App.Controls
{
    /// <summary>
    /// Click it, press a combination on the keyboard, stream deck or macro pad, done. Backspace or Delete on
    /// its own clears it. The arrow opens a list of F13 to F24, which most keyboards cannot type.
    /// </summary>
    internal sealed class HotkeyBox : Control
    {
        private Hotkey hotkey;
        private readonly ContextMenuStrip extraKeys = new ContextMenuStrip();
        private string hint = "";

        public HotkeyBox(string accessibleName)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            AccessibleName = accessibleName;
            AccessibleRole = AccessibleRole.HotkeyField;
            BackColor = Theme.Field;
            ForeColor = Theme.Text;
            Height = Theme.Px(32);
            TabStop = true;
            Cursor = Cursors.Hand;

            DarkMenu.Apply(extraKeys);
            for (int number = 13; number <= 24; number++)
            {
                Hotkey key = Hotkey.Parse("F" + number);
                ToolStripMenuItem item = new ToolStripMenuItem(key.ToString()) { ForeColor = Theme.Text };
                item.Click += delegate { Offer(key); };
                extraKeys.Items.Add(item);
            }
            ToolStripMenuItem none = new ToolStripMenuItem("No hotkey") { ForeColor = Theme.Text };
            none.Click += delegate { Offer(Hotkey.None); };
            extraKeys.Items.Add(new ToolStripSeparator());
            extraKeys.Items.Add(none);
        }

        private static int ArrowWidth
        {
            get { return Theme.Px(28); }
        }

        /// <summary>
        /// Asked when a new combination is pressed. The handler takes it and returns null, or returns the
        /// reason it cannot be used.
        /// </summary>
        public Func<Hotkey, string> Offered;

        public Hotkey Hotkey
        {
            get { return hotkey; }
            set
            {
                hotkey = value;
                hint = "";
                AccessibleDescription = value.ToString();
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.X >= Width - ArrowWidth) extraKeys.Show(this, new Point(0, Height));
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            hint = "";
            Invalidate();
        }

        // Runs before menus, buttons and dialogs see the key, so that Alt and Enter combinations arrive too.
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            Keys modifiers = keyData & Keys.Modifiers;
            if (key == Keys.ControlKey || key == Keys.Menu || key == Keys.ShiftKey
                || key == Keys.LWin || key == Keys.RWin) return true;
            if (key == Keys.Tab || (modifiers == Keys.None && (key == Keys.Escape || key == Keys.Enter)))
            {
                return base.ProcessCmdKey(ref msg, keyData);
            }
            if (modifiers == Keys.None && (key == Keys.Back || key == Keys.Delete))
            {
                Offer(Hotkey.None);
                return true;
            }

            HotkeyModifiers held = HotkeyModifiers.None;
            if ((modifiers & Keys.Control) != 0) held |= HotkeyModifiers.Control;
            if ((modifiers & Keys.Alt) != 0) held |= HotkeyModifiers.Alt;
            if ((modifiers & Keys.Shift) != 0) held |= HotkeyModifiers.Shift;
            if (GetKeyState((int)Keys.LWin) < 0 || GetKeyState((int)Keys.RWin) < 0) held |= HotkeyModifiers.Win;
            Hotkey pressed = new Hotkey(held, (int)key);
            if (pressed.IsAllowed) Offer(pressed);
            else ShowHint("Add Ctrl or Alt to that key");
            return true;
        }

        private void Offer(Hotkey candidate)
        {
            string refusal = Offered == null ? null : Offered(candidate);
            if (refusal == null) Hotkey = candidate;
            else ShowHint(refusal);
        }

        private void ShowHint(string text)
        {
            hint = text;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            string text = hint.Length > 0 ? hint
                : Focused ? (hotkey.IsEmpty ? "Press the keys" : hotkey + "  (press new keys)")
                : hotkey.IsEmpty ? "None" : hotkey.ToString();
            Color color = hint.Length > 0 ? Theme.Warning : hotkey.IsEmpty || Focused ? Theme.Muted : Theme.Text;
            Rectangle area = new Rectangle(Theme.Px(8), 0, Width - Theme.Px(8) - ArrowWidth, Height);
            TextRenderer.DrawText(e.Graphics, text, hint.Length > 0 ? Theme.Small : Font, area, color,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            Theme.DrawArrow(e.Graphics, Width - ArrowWidth / 2, Height / 2);
            using (Pen pen = new Pen(Focused ? Theme.Accent : Theme.Border))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) extraKeys.Dispose();
            base.Dispose(disposing);
        }

        [DllImport("user32.dll")]
        private static extern short GetKeyState(int key);
    }
}
