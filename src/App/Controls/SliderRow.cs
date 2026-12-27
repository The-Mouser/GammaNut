using System;
using System.Drawing;
using System.Windows.Forms;

namespace GammaNut.App.Controls
{
    /// <summary>One setting: its name, a slider and an editable number that always agree.</summary>
    internal sealed class SliderRow : Panel
    {
        private readonly Label caption = new Label();
        private readonly Slider slider;
        private readonly NumberBox number;

        public SliderRow(string name, int minimum, int maximum, int resetValue, bool hundredths, string unit)
        {
            BackColor = Theme.Window;
            slider = new Slider(name, minimum, maximum, resetValue);
            number = new NumberBox(name, minimum, maximum, hundredths, unit);
            caption.Text = name;
            caption.TextAlign = ContentAlignment.MiddleLeft;
            Controls.Add(caption);
            Controls.Add(slider);
            Controls.Add(number);
            slider.TabIndex = 0;
            number.TabIndex = 1;
            // Last, because it runs OnLayout, which needs the three controls above.
            Height = Theme.Px(44);

            slider.Moved += delegate { number.Value = slider.Value; OnEdited(); };
            number.Edited += delegate { slider.Value = number.Value; OnEdited(); };
        }

        /// <summary>Raised on every change the person makes, while a drag is still going on.</summary>
        public event EventHandler Edited;

        public int Value
        {
            get { return slider.Value; }
            set
            {
                slider.Value = value;
                number.Value = value;
            }
        }

        private void OnEdited()
        {
            if (Edited != null) Edited(this, EventArgs.Empty);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            int captionWidth = Theme.Px(120);
            int gap = Theme.Px(16);
            caption.SetBounds(0, 0, captionWidth, Height);
            number.Location = new Point(Width - number.Width, (Height - number.Height) / 2);
            slider.SetBounds(captionWidth, 0, Math.Max(1, number.Left - gap - captionWidth), Height);
        }
    }
}
