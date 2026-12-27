using System;
using System.Drawing;
using System.Windows.Forms;

namespace GammaNut.App.Controls
{
    internal class FlatButton : Button
    {
        public FlatButton(string text, bool primary)
        {
            this.primary = primary;
            Text = text;
            UseMnemonic = false;
            FlatStyle = FlatStyle.Flat;
            Font = primary ? Theme.Strong : Theme.Body;
            BackColor = primary ? Theme.Accent : Theme.Card;
            ForeColor = primary ? Color.Black : Theme.Text;
            FlatAppearance.BorderColor = primary ? Theme.Accent : Theme.Border;
            FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(138, 210, 16) : Theme.CardHover;
            FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(98, 155, 0) : Theme.Track;
            Height = Theme.Px(32);
            Cursor = Cursors.Hand;
        }

        private readonly bool primary;
        private bool opensList;

        /// <summary>Gives the button the look of a field that opens a list.</summary>
        protected void MakeChoice()
        {
            opensList = true;
            TextAlign = ContentAlignment.MiddleLeft;
            BackColor = Theme.Field;
            AutoEllipsis = true;
            Padding = new Padding(Theme.Px(4), 0, Theme.Px(20), 0);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            if (!primary) return;
            BackColor = Enabled ? Theme.Accent : Theme.Card;
            FlatAppearance.BorderColor = Enabled ? Theme.Accent : Theme.Border;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (opensList) Theme.DrawArrow(e.Graphics, Width - Theme.Px(16), Height / 2);
            if (!Enabled)
            {
                // Windows draws disabled text almost black, which cannot be read on a dark button.
                Rectangle inside = Rectangle.Inflate(ClientRectangle, -2, -2);
                using (SolidBrush brush = new SolidBrush(BackColor)) e.Graphics.FillRectangle(brush, inside);
                TextRenderer.DrawText(e.Graphics, Text, Font, inside, Theme.Border,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            if (Focused && ShowFocusCues)
            {
                using (Pen pen = new Pen(Color.White)) e.Graphics.DrawRectangle(pen, 2, 2, Width - 5, Height - 5);
            }
        }
    }

    /// <summary>A button that opens a dark menu of choices and shows the chosen one.</summary>
    internal sealed class ChoiceButton : FlatButton
    {
        private readonly ContextMenuStrip menu = new ContextMenuStrip();

        public ChoiceButton(string accessibleName) : base("", false)
        {
            AccessibleName = accessibleName;
            MakeChoice();
            DarkMenu.Apply(menu);
        }

        public event EventHandler Chosen;

        public object Choice { get; private set; }

        public void AddChoice(string text, object value)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text.Replace("&", "&&"));
            item.Tag = value;
            item.ForeColor = Theme.Text;
            item.Click += delegate
            {
                Select(value);
                if (Chosen != null) Chosen(this, EventArgs.Empty);
            };
            menu.Items.Add(item);
        }

        public void Select(object value)
        {
            foreach (ToolStripMenuItem item in menu.Items)
            {
                item.Checked = Equals(item.Tag, value);
                if (!item.Checked) continue;
                Choice = value;
                Text = item.Text.Replace("&&", "&");
            }
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            menu.MinimumSize = new Size(Width, 0);
            menu.Show(this, new Point(0, Height));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) menu.Dispose();
            base.Dispose(disposing);
        }
    }

    internal static class DarkMenu
    {
        public static void Apply(ToolStrip menu)
        {
            menu.Renderer = new ToolStripProfessionalRenderer(new Colors()) { RoundedEdges = false };
            menu.BackColor = Theme.Card;
            menu.ForeColor = Theme.Text;
            menu.Font = Theme.Body;
        }

        private sealed class Colors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Theme.Card; } }
            public override Color ImageMarginGradientBegin { get { return Theme.Card; } }
            public override Color ImageMarginGradientMiddle { get { return Theme.Card; } }
            public override Color ImageMarginGradientEnd { get { return Theme.Card; } }
            public override Color MenuBorder { get { return Theme.Border; } }
            public override Color MenuItemBorder { get { return Theme.Accent; } }
            public override Color MenuItemSelected { get { return Theme.CardHover; } }
            public override Color MenuItemSelectedGradientBegin { get { return Theme.CardHover; } }
            public override Color MenuItemSelectedGradientEnd { get { return Theme.CardHover; } }
            public override Color CheckBackground { get { return Theme.Accent; } }
            public override Color CheckSelectedBackground { get { return Theme.Accent; } }
            public override Color CheckPressedBackground { get { return Theme.Accent; } }
            public override Color ButtonSelectedBorder { get { return Theme.Accent; } }
            public override Color SeparatorDark { get { return Theme.Track; } }
            public override Color SeparatorLight { get { return Theme.Card; } }
        }
    }
}
