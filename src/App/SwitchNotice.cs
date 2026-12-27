using System;
using System.Drawing;
using System.Windows.Forms;
using GammaNut.App.Controls;

namespace GammaNut.App
{
    /// <summary>A small note with the profile's name. It never takes focus or mouse clicks from a game.</summary>
    internal sealed class SwitchNotice : Form
    {
        private readonly Timer timer = new Timer { Interval = 1300 };
        private string message = "";

        public SwitchNotice()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Sidebar;
            Opacity = 0.92;
            DoubleBuffered = true;
            timer.Tick += delegate { timer.Stop(); Hide(); };
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                const int TopMost = 0x8, Transparent = 0x20, ToolWindow = 0x80, NoActivate = 0x08000000;
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= TopMost | Transparent | ToolWindow | NoActivate;
                return parameters;
            }
        }

        public void Announce(string text)
        {
            message = text;
            Size measured = TextRenderer.MeasureText(text, Theme.Title, Size.Empty, TextFormatFlags.NoPrefix);
            Size = new Size(measured.Width + Theme.Px(40), Theme.Px(48));
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Right - Width - Theme.Px(24), area.Top + Theme.Px(24));
            Invalidate();
            if (!Visible) Show();
            timer.Stop();
            timer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (SolidBrush bar = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(bar, 0, 0, Theme.Px(4), Height);
            TextRenderer.DrawText(e.Graphics, message, Theme.Title,
                new Rectangle(Theme.Px(4), 0, Width - Theme.Px(4), Height), Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
