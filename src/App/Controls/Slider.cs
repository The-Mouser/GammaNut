using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GammaNut.Core;

namespace GammaNut.App.Controls
{
    /// <summary>A flat slider with a filled track. Works with mouse, wheel and arrow keys.</summary>
    internal sealed class Slider : Control
    {
        private readonly int minimum;
        private readonly int maximum;
        private readonly int resetValue;
        private int current;
        private bool dragging;

        public Slider(string name, int minimum, int maximum, int resetValue)
        {
            this.minimum = minimum;
            this.maximum = maximum;
            this.resetValue = resetValue;
            current = resetValue;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            AccessibleRole = AccessibleRole.Slider;
            AccessibleName = name;
            Cursor = Cursors.Hand;
        }

        /// <summary>Raised only when the person moves the slider, never when code sets Value.</summary>
        public event EventHandler Moved;

        public int Value
        {
            get { return current; }
            set
            {
                value = Limits.Clamp(value, minimum, maximum);
                if (value == current) return;
                current = value;
                AccessibleDescription = value.ToString();
                Invalidate();
            }
        }

        private int Knob
        {
            get { return Theme.Px(16); }
        }

        private void MoveTo(int value)
        {
            int before = current;
            Value = value;
            if (current != before && Moved != null) Moved(this, EventArgs.Empty);
        }

        private void MoveToPoint(int x)
        {
            double usable = Math.Max(1, Width - Knob);
            MoveTo(minimum + (int)Math.Round((x - Knob / 2.0) / usable * (maximum - minimum)));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            if (e.Clicks == 2)
            {
                MoveTo(resetValue);
                return;
            }
            dragging = true;
            MoveToPoint(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging) MoveToPoint(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragging = false;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (Focused) MoveTo(current + Math.Sign(e.Delta));
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Left:
                case Keys.Right:
                case Keys.Up:
                case Keys.Down:
                    return true;
                default:
                    return base.IsInputKey(keyData);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            switch (e.KeyCode)
            {
                case Keys.Left:
                case Keys.Down: MoveTo(current - 1); break;
                case Keys.Right:
                case Keys.Up: MoveTo(current + 1); break;
                case Keys.PageDown: MoveTo(current - 10); break;
                case Keys.PageUp: MoveTo(current + 10); break;
                case Keys.Home: MoveTo(minimum); break;
                case Keys.End: MoveTo(maximum); break;
                default: return;
            }
            e.Handled = true;
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            dragging = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int thickness = Theme.Px(4);
            int middle = Height / 2;
            int center = Knob / 2 + (int)Math.Round((Width - Knob) * (double)(current - minimum) / (maximum - minimum));

            Theme.FillRound(g, Theme.Track,
                new Rectangle(Knob / 2, middle - thickness / 2, Width - Knob, thickness), thickness / 2);
            if (center - Knob / 2 > thickness)
            {
                Theme.FillRound(g, Theme.Accent,
                    new Rectangle(Knob / 2, middle - thickness / 2, center - Knob / 2, thickness), thickness / 2);
            }

            Rectangle knob = new Rectangle(center - Knob / 2 + 1, middle - Knob / 2 + 1, Knob - 2, Knob - 2);
            using (SolidBrush brush = new SolidBrush(Focused ? Color.White : Theme.Text)) g.FillEllipse(brush, knob);
            using (Pen pen = new Pen(Theme.Accent, Theme.Px(Focused ? 3 : 2))) g.DrawEllipse(pen, knob);
        }
    }
}
