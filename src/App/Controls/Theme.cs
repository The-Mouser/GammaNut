using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GammaNut.App.Controls
{
    /// <summary>Colours, fonts and scaling in one place, so the look can change without touching the forms.</summary>
    internal static class Theme
    {
        public static readonly Color Window = Color.FromArgb(24, 24, 24);
        public static readonly Color Sidebar = Color.FromArgb(17, 17, 17);
        public static readonly Color Card = Color.FromArgb(36, 36, 36);
        public static readonly Color CardHover = Color.FromArgb(48, 48, 48);
        public static readonly Color Field = Color.FromArgb(12, 12, 12);
        public static readonly Color Border = Color.FromArgb(112, 112, 112);
        public static readonly Color Track = Color.FromArgb(82, 82, 82);
        public static readonly Color Text = Color.FromArgb(238, 238, 238);
        public static readonly Color Muted = Color.FromArgb(168, 168, 168);
        public static readonly Color Accent = Color.FromArgb(118, 185, 0);
        public static readonly Color Warning = Color.FromArgb(255, 193, 77);

        public static readonly Font Body = new Font("Segoe UI", 9.75f);
        public static readonly Font Small = new Font("Segoe UI", 8.5f);
        public static readonly Font Strong = new Font("Segoe UI", 9.75f, FontStyle.Bold);

        public static readonly Font Title = new Font("Segoe UI", 14f);

        private static readonly float Factor = ReadFactor();

        /// <summary>Converts a size designed at 100% to the display scale that Windows is using.</summary>
        public static int Px(int size)
        {
            return (int)Math.Round(size * Factor);
        }

        public static Size Px(int width, int height)
        {
            return new Size(Px(width), Px(height));
        }

        public static void Prepare(Form form)
        {
            form.AutoScaleMode = AutoScaleMode.None;
            form.BackColor = Window;
            form.ForeColor = Text;
            form.Font = Body;
            form.HandleCreated += delegate { DarkenTitleBar(form.Handle); };
        }

        public static void FillRound(Graphics g, Color color, Rectangle bounds, int radius)
        {
            using (GraphicsPath path = Round(bounds, radius))
            using (SolidBrush brush = new SolidBrush(color)) g.FillPath(brush, path);
        }

        /// <summary>The small "opens a list" arrow.</summary>
        public static void DrawArrow(Graphics g, int centerX, int centerY)
        {
            int size = Px(4);
            int top = centerY - size / 2;
            SmoothingMode before = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen pen = new Pen(Muted, Px(2)))
            {
                g.DrawLines(pen, new[]
                {
                    new Point(centerX - size, top), new Point(centerX, top + size), new Point(centerX + size, top)
                });
            }
            g.SmoothingMode = before;
        }

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            int d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static float ReadFactor()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
        }

        private static void DarkenTitleBar(IntPtr window)
        {
            const int UseImmersiveDarkMode = 20;
            int on = 1;
            try { DwmSetWindowAttribute(window, UseImmersiveDarkMode, ref on, sizeof(int)); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    }
}
