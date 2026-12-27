using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using GammaNut.App.Controls;
using GammaNut.Core;

namespace GammaNut.App
{
    /// <summary>
    /// Draws stream deck keys, at the size of the sharpest keys that Elgato makes. The window shows the same
    /// drawing, so what the user picks is what the key gets.
    /// </summary>
    internal static class KeyArt
    {
        public const int Size = 144;

        // The icons are drawn on a square of 100 by 100.
        private const float Grid = 100;

        private static readonly Color Idle = Color.FromArgb(24, 24, 24);
        private static readonly Color Active = Color.FromArgb(36, 48, 15);
        private static readonly Color[] Channels = { Color.FromArgb(240, 84, 84), Color.FromArgb(96, 208, 96), Color.FromArgb(96, 150, 255) };

        /// <param name="picture">The user's own picture, or null for a built-in icon.</param>
        /// <param name="hasText">Leaves room at the bottom, where the Stream Deck app writes the text.</param>
        public static Bitmap Draw(string icon, Image picture, ColorSettings settings, bool hasText, bool active)
        {
            Bitmap key = new Bitmap(Size, Size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(key))
            {
                Color back = active ? Active : Idle;
                g.Clear(back);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                if (picture != null) g.DrawImage(picture, 0, 0, Size, Size);
                else
                {
                    int side = hasText ? 76 : 104;
                    GraphicsState before = g.Save();
                    g.TranslateTransform((Size - side) / 2f, hasText ? 14 : (Size - side) / 2f);
                    g.ScaleTransform(side / Grid, side / Grid);
                    if (icon == KeyIcons.Curve) DrawCurve(g, settings);
                    else DrawIcon(g, icon, active ? Theme.Accent : Theme.Text, back);
                    g.Restore(before);
                }
                if (active)
                {
                    using (GraphicsPath frame = Theme.Round(new Rectangle(4, 4, Size - 9, Size - 9), 16))
                    using (Pen pen = new Pen(Theme.Accent, 8)) g.DrawPath(pen, frame);
                }
            }
            return key;
        }

        public static byte[] ToPng(Image image)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                image.Save(stream, ImageFormat.Png);
                return stream.ToArray();
            }
        }

        private static void DrawCurve(Graphics g, ColorSettings settings)
        {
            using (Pen pen = new Pen(Theme.Track, 4)) g.DrawLine(pen, 0, Grid, Grid, 0);
            if (settings.ChannelsMatch)
            {
                DrawChannel(g, settings.Red, Theme.Accent);
                return;
            }
            DrawChannel(g, settings.Red, Channels[0]);
            DrawChannel(g, settings.Green, Channels[1]);
            DrawChannel(g, settings.Blue, Channels[2]);
        }

        private static void DrawChannel(Graphics g, ChannelSettings channel, Color color)
        {
            const int steps = 32;
            ushort[] curve = GammaCurve.Build(channel);
            PointF[] points = new PointF[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                int index = i * (GammaCurve.Points - 1) / steps;
                points[i] = new PointF(Grid * i / steps, Grid - Grid * curve[index] / ushort.MaxValue);
            }
            using (Pen pen = NewPen(color, 9)) g.DrawLines(pen, points);
        }

        /// <param name="back">Used for the holes in a shape.</param>
        private static void DrawIcon(Graphics g, string icon, Color color, Color back)
        {
            using (SolidBrush fill = new SolidBrush(color))
            using (SolidBrush hole = new SolidBrush(back))
            using (Pen line = NewPen(color, 8))
            using (Pen cut = NewPen(back, 6))
            {
                switch (icon)
                {
                    case "Sun":
                        Circle(g, fill, 50, 50, 21);
                        for (int i = 0; i < 8; i++)
                        {
                            double angle = i * Math.PI / 4;
                            float x = (float)Math.Cos(angle), y = (float)Math.Sin(angle);
                            g.DrawLine(line, 50 + 33 * x, 50 + 33 * y, 50 + 44 * x, 50 + 44 * y);
                        }
                        break;
                    case "Moon":
                        Circle(g, fill, 48, 52, 40);
                        Circle(g, hole, 66, 38, 34);
                        break;
                    case "Eye":
                        using (GraphicsPath lid = new GraphicsPath())
                        {
                            lid.AddBezier(4, 50, 26, 14, 74, 14, 96, 50);
                            lid.AddBezier(96, 50, 74, 86, 26, 86, 4, 50);
                            g.FillPath(fill, lid);
                        }
                        Circle(g, hole, 50, 50, 21);
                        Circle(g, fill, 50, 50, 11);
                        break;
                    case "Crosshair":
                        g.DrawEllipse(line, 18, 18, 64, 64);
                        g.DrawLine(line, 50, 5, 50, 32);
                        g.DrawLine(line, 50, 68, 50, 95);
                        g.DrawLine(line, 5, 50, 32, 50);
                        g.DrawLine(line, 68, 50, 95, 50);
                        Circle(g, fill, 50, 50, 5);
                        break;
                    case "Flashlight":
                        Polygon(g, fill, 4, 40, 34, 40, 50, 28, 50, 72, 34, 60, 4, 60);
                        g.DrawLine(line, 64, 50, 94, 50);
                        g.DrawLine(line, 63, 33, 88, 19);
                        g.DrawLine(line, 63, 67, 88, 81);
                        break;
                    case "Lightning":
                        Polygon(g, fill, 58, 3, 18, 56, 46, 56, 38, 97, 82, 40, 53, 40);
                        break;
                    case "Flame":
                        using (GraphicsPath flame = new GraphicsPath())
                        {
                            flame.AddBezier(52, 3, 58, 28, 84, 38, 82, 66);
                            flame.AddBezier(82, 66, 80, 86, 66, 97, 50, 97);
                            flame.AddBezier(50, 97, 32, 97, 18, 84, 18, 64);
                            flame.AddBezier(18, 64, 18, 48, 28, 42, 32, 28);
                            flame.AddBezier(32, 28, 40, 34, 42, 40, 43, 46);
                            flame.AddBezier(43, 46, 52, 36, 56, 20, 52, 3);
                            g.FillPath(fill, flame);
                        }
                        using (GraphicsPath core = new GraphicsPath())
                        {
                            core.AddBezier(52, 56, 54, 66, 66, 70, 64, 82);
                            core.AddBezier(64, 82, 62, 92, 38, 92, 37, 80);
                            core.AddBezier(37, 80, 37, 70, 48, 68, 52, 56);
                            g.FillPath(hole, core);
                        }
                        break;
                    case "Skull":
                        Circle(g, fill, 50, 42, 37);
                        Box(g, fill, 30, 62, 40, 32, 8);
                        Circle(g, hole, 35, 46, 10);
                        Circle(g, hole, 65, 46, 10);
                        Polygon(g, hole, 50, 57, 44, 68, 56, 68);
                        g.DrawLine(cut, 43, 84, 43, 97);
                        g.DrawLine(cut, 57, 84, 57, 97);
                        break;
                    case "Controller":
                        using (GraphicsPath pad = new GraphicsPath())
                        {
                            pad.AddBezier(26, 26, 40, 24, 60, 24, 74, 26);
                            pad.AddBezier(74, 26, 92, 30, 102, 78, 90, 82);
                            pad.AddBezier(90, 82, 80, 84, 76, 68, 66, 66);
                            pad.AddLine(66, 66, 34, 66);
                            pad.AddBezier(34, 66, 24, 68, 20, 84, 10, 82);
                            pad.AddBezier(10, 82, -2, 78, 8, 30, 26, 26);
                            g.FillPath(fill, pad);
                        }
                        g.DrawLine(cut, 22, 46, 40, 46);
                        g.DrawLine(cut, 31, 37, 31, 55);
                        Circle(g, hole, 64, 52, 5);
                        Circle(g, hole, 74, 40, 5);
                        break;
                    case "Film":
                        Box(g, fill, 5, 16, 90, 68, 8);
                        Polygon(g, hole, 41, 34, 41, 66, 67, 50);
                        for (int i = 0; i < 4; i++)
                        {
                            Box(g, hole, 12, 22 + i * 16, 9, 8, 2);
                            Box(g, hole, 79, 22 + i * 16, 9, 8, 2);
                        }
                        break;
                    case "Monitor":
                        Box(g, fill, 4, 14, 92, 60, 8);
                        Box(g, hole, 13, 23, 74, 42, 3);
                        Box(g, fill, 42, 72, 16, 14, 1);
                        Box(g, fill, 28, 84, 44, 8, 3);
                        break;
                    case "Chat":
                        Box(g, fill, 5, 14, 90, 58, 16);
                        Polygon(g, fill, 24, 66, 24, 94, 52, 68);
                        for (int i = 0; i < 3; i++) Circle(g, hole, 30 + i * 20, 43, 6);
                        break;
                    case "Star":
                        PointF[] star = new PointF[10];
                        for (int i = 0; i < star.Length; i++)
                        {
                            double angle = -Math.PI / 2 + i * Math.PI / 5;
                            double radius = i % 2 == 0 ? 48 : 20;
                            star[i] = new PointF(50 + (float)(radius * Math.Cos(angle)), 53 + (float)(radius * Math.Sin(angle)));
                        }
                        g.FillPolygon(fill, star);
                        break;
                    case "Heart":
                        using (GraphicsPath heart = new GraphicsPath())
                        {
                            heart.AddBezier(50, 28, 42, 6, 6, 8, 6, 38);
                            heart.AddBezier(6, 38, 6, 62, 36, 78, 50, 93);
                            heart.AddBezier(50, 93, 64, 78, 94, 62, 94, 38);
                            heart.AddBezier(94, 38, 94, 8, 58, 6, 50, 28);
                            g.FillPath(fill, heart);
                        }
                        break;
                    case "Peanut":
                        g.TranslateTransform(50, 50);
                        g.RotateTransform(35);
                        g.TranslateTransform(-50, -50);
                        Circle(g, fill, 50, 26, 23);
                        Circle(g, fill, 50, 71, 27);
                        Box(g, fill, 33, 28, 34, 40, 4);
                        g.DrawLine(cut, 42, 18, 42, 26);
                        g.DrawLine(cut, 57, 26, 57, 34);
                        g.DrawLine(cut, 44, 44, 44, 52);
                        g.DrawLine(cut, 60, 60, 60, 68);
                        g.DrawLine(cut, 40, 70, 40, 78);
                        g.DrawLine(cut, 54, 80, 54, 86);
                        break;
                }
            }
        }

        private static Pen NewPen(Color color, float width)
        {
            return new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        }

        private static void Circle(Graphics g, Brush brush, float x, float y, float radius)
        {
            g.FillEllipse(brush, x - radius, y - radius, radius * 2, radius * 2);
        }

        private static void Box(Graphics g, Brush brush, int x, int y, int width, int height, int radius)
        {
            using (GraphicsPath path = Theme.Round(new Rectangle(x, y, width, height), radius)) g.FillPath(brush, path);
        }

        private static void Polygon(Graphics g, Brush brush, params float[] xy)
        {
            PointF[] points = new PointF[xy.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
            g.FillPolygon(brush, points);
        }
    }
}
