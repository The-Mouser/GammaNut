using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using GammaNut.Core;

namespace GammaNut.App.Controls
{
    /// <summary>
    /// The editable number beside a slider. A typed value takes effect on Enter, on leaving the box, or after a
    /// short pause, so that typing "55" does not flash the screen to 5 on the way. The arrow keys step at once.
    /// </summary>
    internal sealed class NumberBox : Panel
    {
        private readonly TextBox input = new TextBox();
        private readonly Label unit = new Label();
        private readonly Timer pause = new Timer();
        private readonly int minimum;
        private readonly int maximum;
        private readonly bool hundredths;
        private int current;
        private bool updating;

        public NumberBox(string name, int minimum, int maximum, bool hundredths, string unitText)
        {
            this.minimum = minimum;
            this.maximum = maximum;
            this.hundredths = hundredths;
            BackColor = Theme.Field;
            Size = Theme.Px(78, 30);

            input.BorderStyle = BorderStyle.None;
            input.BackColor = Theme.Field;
            input.ForeColor = Theme.Text;
            input.Font = Theme.Body;
            input.TextAlign = HorizontalAlignment.Right;
            input.MaxLength = 6;
            input.AccessibleName = name + " value";
            input.SetBounds(Theme.Px(6), (Height - input.PreferredHeight) / 2, Theme.Px(46), input.PreferredHeight);

            unit.Text = unitText;
            unit.ForeColor = Theme.Muted;
            unit.TextAlign = ContentAlignment.MiddleLeft;
            unit.SetBounds(Theme.Px(52), Theme.Px(1), Theme.Px(24), Height - Theme.Px(2));

            Controls.Add(input);
            Controls.Add(unit);
            pause.Interval = 600;
            pause.Tick += delegate { Commit(false); };
            input.TextChanged += delegate
            {
                if (updating) return;
                pause.Stop();
                pause.Start();
            };
            input.GotFocus += delegate { input.SelectAll(); Invalidate(); };
            input.LostFocus += delegate { Commit(true); Invalidate(); };
            input.KeyDown += OnInputKeyDown;
            unit.Click += delegate { input.Focus(); };
        }

        public event EventHandler Edited;

        public int Value
        {
            get { return current; }
            set
            {
                current = Limits.Clamp(value, minimum, maximum);
                ShowCurrent();
            }
        }

        private void ShowCurrent()
        {
            updating = true;
            input.Text = hundredths
                ? (current / 100m).ToString("0.00", CultureInfo.CurrentCulture)
                : current.ToString(CultureInfo.CurrentCulture);
            updating = false;
        }

        private void Commit(bool finished)
        {
            pause.Stop();
            decimal typed;
            // A comma or a point both work as the decimal mark, whatever the Windows region is.
            string text = input.Text.Trim().Replace(',', '.');
            bool valid = decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out typed);
            if (valid)
            {
                if (hundredths) typed *= 100;
                int value = Limits.Clamp((int)Math.Round(typed), minimum, maximum);
                if (value != current)
                {
                    current = value;
                    if (Edited != null) Edited(this, EventArgs.Empty);
                }
            }
            if (finished) ShowCurrent();
        }

        private void Step(int amount)
        {
            Commit(false);
            int value = Limits.Clamp(current + amount, minimum, maximum);
            if (value == current) return;
            Value = value;
            input.SelectAll();
            if (Edited != null) Edited(this, EventArgs.Empty);
        }

        private void OnInputKeyDown(object sender, KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Enter:
                    Commit(true);
                    input.SelectAll();
                    break;
                case Keys.Escape:
                    pause.Stop();
                    ShowCurrent();
                    input.SelectAll();
                    break;
                case Keys.Up: Step(1); break;
                case Keys.Down: Step(-1); break;
                default: return;
            }
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(input.Focused ? Theme.Accent : Theme.Border))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) pause.Dispose();
            base.Dispose(disposing);
        }
    }
}
