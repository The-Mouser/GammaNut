using System;
using System.IO;
using System.Text;

namespace GammaNut.Core
{
    /// <summary>
    /// Keeps a profile that came just before a crash from coming back at every start. A small file marks the
    /// first moments after GammaNut starts changing colors. A normal exit or a quiet half minute removes it. If
    /// it is still there at the next start, something ended abruptly, and the last profile stays off.
    /// </summary>
    public sealed class StartGuard
    {
        private readonly string path;

        public StartGuard(string path)
        {
            this.path = path;
            LastRunBroke = File.Exists(path);
            // One careful start is enough. The next change of colors sets the mark again.
            End();
        }

        public bool LastRunBroke { get; private set; }

        /// <summary>Sets the mark. It is forced to the disk, or a system crash could lose it.</summary>
        public void Begin()
        {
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

        public void End()
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
