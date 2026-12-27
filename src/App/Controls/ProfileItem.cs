using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GammaNut.App.Controls
{
    /// <summary>
    /// One line in the profile list: a name with its hotkey below. The active one has a green bar, and one with
    /// changes that are not applied yet says so.
    /// </summary>
    internal sealed class ProfileItem : Control
    {
        private readonly string detail;
        private readonly bool active;
        private readonly bool isPreview;
        private bool hovered;

        public ProfileItem(string name, string hotkey, bool active, bool isPreview)
        {
            Text = name;
            detail = isPreview ? "Not applied \u00B7 " + hotkey : hotkey;
            this.active = active;
            this.isPreview = isPreview;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Theme.Sidebar;
            Height = Theme.Px(40);
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.RadioButton;
            AccessibleName = name + (active ? ", active" : "");
            AccessibleDescription = detail;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle all = new Rectangle(0, 0, Width - 1, Height - 1);
            if (active || hovered) Theme.FillRound(g, active ? Theme.CardHover : Theme.Card, all, Theme.Px(3));
            if (active) Theme.FillRound(g, Theme.Accent, new Rectangle(0, 0, Theme.Px(4), Height), Theme.Px(1));
            if (Focused)
            {
                using (GraphicsPath path = Theme.Round(all, Theme.Px(3)))
                using (Pen pen = new Pen(Theme.Border)) g.DrawPath(pen, path);
            }

            const TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
                | TextFormatFlags.Left | TextFormatFlags.VerticalCenter;
            int left = Theme.Px(14);
            int width = Width - left - Theme.Px(8);
            TextRenderer.DrawText(g, Text, active ? Theme.Strong : Theme.Body,
                new Rectangle(left, Theme.Px(2), width, Theme.Px(20)), Theme.Text, flags);
            TextRenderer.DrawText(g, detail, Theme.Small,
                new Rectangle(left, Theme.Px(20), width, Theme.Px(18)), isPreview ? Theme.Warning : Theme.Muted, flags);
        }
    }
}
