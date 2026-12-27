using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using GammaNut.Core;

namespace GammaNut.App
{
    /// <summary>
    /// The user's own pictures for stream deck keys. A chosen file is decoded once, drawn at key size and written
    /// out as a new small PNG. Only that new PNG is kept and sent on, so nothing else in the original file, such
    /// as a photo's location or hidden data, gets any further. Pictures are never part of an export or an import.
    /// </summary>
    internal sealed class KeyPictures : IDisposable
    {
        private readonly string folder;
        private readonly Dictionary<string, Bitmap> loaded = new Dictionary<string, Bitmap>();
        private readonly Dictionary<int, Drawing> drawings = new Dictionary<int, Drawing>();

        private sealed class Drawing
        {
            public string Icon;
            public ColorSettings Settings;
            public bool HasText;
            public bool Active;
            public string Base64;
        }

        public KeyPictures(string folder)
        {
            this.folder = folder;
        }

        /// <summary>Opens a file that the user picked and crops it to a square at key size.</summary>
        public static Bitmap Open(string path)
        {
            return Decode(Read(path));
        }

        /// <summary>Keeps a picture and returns its icon name.</summary>
        public string Store(Bitmap picture)
        {
            byte[] png = KeyArt.ToPng(picture);
            string icon = KeyIcons.NameFor(png);
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(PathOf(icon), png);
            if (!loaded.ContainsKey(icon)) loaded.Add(icon, new Bitmap(picture));
            return icon;
        }

        /// <summary>Returns null for a built-in icon, and for a picture that is gone or was changed.</summary>
        public Bitmap Get(string icon)
        {
            if (!KeyIcons.IsPicture(icon)) return null;
            Bitmap picture;
            if (loaded.TryGetValue(icon, out picture)) return picture;
            try
            {
                byte[] png = Read(PathOf(icon));
                if (KeyIcons.NameFor(png) == icon) picture = Decode(png);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ProfileFormatException) { }
            loaded.Add(icon, picture);
            return picture;
        }

        public void Delete(string icon)
        {
            if (!KeyIcons.IsPicture(icon)) return;
            Bitmap picture;
            if (loaded.TryGetValue(icon, out picture) && picture != null) picture.Dispose();
            loaded.Remove(icon);
            try
            {
                File.Delete(PathOf(icon));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>The finished key as base64, for the plugin. A key is only drawn again when its look changes.</summary>
        public string DrawKey(Profile profile, bool active)
        {
            int slot = profile == null ? 0 : profile.Slot;
            string icon = profile == null ? KeyIcons.Curve : profile.KeyIcon;
            ColorSettings settings = profile == null ? ColorSettings.Default : profile.Settings;
            bool hasText = profile == null || profile.KeyText != "";

            Drawing drawing;
            if (drawings.TryGetValue(slot, out drawing) && drawing.Icon == icon && drawing.Settings.Equals(settings)
                && drawing.HasText == hasText && drawing.Active == active) return drawing.Base64;
            using (Bitmap key = KeyArt.Draw(icon, Get(icon), settings, hasText, active))
            {
                drawing = new Drawing
                {
                    Icon = icon, Settings = settings, HasText = hasText, Active = active,
                    Base64 = Convert.ToBase64String(KeyArt.ToPng(key))
                };
            }
            drawings[slot] = drawing;
            return drawing.Base64;
        }

        private string PathOf(string icon)
        {
            return Path.Combine(folder, icon + ".png");
        }

        private static byte[] Read(string path)
        {
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length > PictureHeader.MaxFileBytes) throw new ProfileFormatException("The picture is larger than 10 MB.");
                byte[] file = new byte[stream.Length];
                int length = 0;
                int read;
                while (length < file.Length && (read = stream.Read(file, length, file.Length - length)) > 0) length += read;
                return file;
            }
        }

        private static Bitmap Decode(byte[] file)
        {
            if (!PictureHeader.IsAcceptable(file))
            {
                throw new ProfileFormatException("Only PNG and JPEG pictures of up to 8192 by 8192 pixels work.");
            }
            try
            {
                using (MemoryStream stream = new MemoryStream(file, false))
                using (Image source = Image.FromStream(stream, false, true))
                {
                    Bitmap picture = new Bitmap(KeyArt.Size, KeyArt.Size, PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(picture))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        int side = Math.Min(source.Width, source.Height);
                        g.DrawImage(source, new Rectangle(0, 0, KeyArt.Size, KeyArt.Size),
                            new Rectangle((source.Width - side) / 2, (source.Height - side) / 2, side, side), GraphicsUnit.Pixel);
                    }
                    return picture;
                }
            }
            // Windows reports a damaged picture in any of these ways, the last one even with plenty of memory left.
            catch (ArgumentException) { }
            catch (ExternalException) { }
            catch (OutOfMemoryException) { }
            throw new ProfileFormatException("The picture is damaged.");
        }

        public void Dispose()
        {
            foreach (Bitmap picture in loaded.Values)
            {
                if (picture != null) picture.Dispose();
            }
        }
    }
}
