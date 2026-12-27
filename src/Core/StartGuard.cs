using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GammaNut.Core
{
    /// <summary>
    /// Keeps a crash from repeating at every start. A small file marks the time from when the graphics driver is
    /// first used, or new colors go on screen, until that has lasted half a minute. A normal exit removes it too.
    /// If it is still there at the next start, something ended abruptly: the last profile stays off, and a start
    /// by Windows asks before it uses the driver. It stays there until a run goes well.
    /// </summary>
    public sealed class StartGuard
    {
        private readonly string path;
        private readonly HashSet<ColorSettings> proven = new HashSet<ColorSettings> { ColorSettings.Default };
        private List<ColorSettings> onScreen = new List<ColorSettings>();
        private bool marked;

        public StartGuard(string path)
        {
            this.path = path;
            LastRunBroke = marked = File.Exists(path);
        }

        public bool LastRunBroke { get; private set; }

        /// <summary>Call before the first use of the graphics driver.</summary>
        public void BeginStart()
        {
            if (!marked) Mark();
        }

        /// <summary>Call when the driver was not ready, so nothing came of the start.</summary>
        public void CancelStart()
        {
            if (!LastRunBroke) End();
        }

        /// <summary>
        /// Call before colors go on screen. Returns true when some of them have not proven themselves in this
        /// run. Then call <see cref="Survived"/> if they last.
        /// </summary>
        public bool Watch(List<ColorSettings> colors)
        {
            onScreen = colors;
            if (colors.TrueForAll(proven.Contains)) return false;
            if (!marked) Mark();
            return true;
        }

        public void Survived()
        {
            foreach (ColorSettings colors in onScreen) proven.Add(colors);
            End();
        }

        /// <summary>Removes the mark, because the app or Windows is ending in the normal way.</summary>
        public void End()
        {
            marked = false;
            try
            {
                File.Delete(path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>Forces the file to the disk, or a system crash could lose it.</summary>
        private void Mark()
        {
            marked = true;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                byte[] text = Encoding.ASCII.GetBytes("GammaNut removes this file by itself." + Environment.NewLine);
                using (FileStream file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 4096, FileOptions.WriteThrough))
                {
                    file.Write(text, 0, text.Length);
                    file.Flush(true);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
