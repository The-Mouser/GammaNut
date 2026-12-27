using System;
using System.IO;
using System.Text;
using System.Threading;

namespace GammaNut.Core
{
    /// <summary>Loads and saves the settings file.</summary>
    public sealed class ProfileStore
    {
        public const int SlotCount = 10;

        private const int OpenAttempts = 4;
        private const int RetryDelayMs = 250;

        private readonly string path;
        private bool unread;

        public ProfileStore(string path)
        {
            this.path = path;
        }

        /// <summary>Set when a damaged settings file was put aside, so the app can say so.</summary>
        public string DamagedCopy { get; private set; }

        /// <summary>Why the last load or save failed, or null.</summary>
        public string Problem { get; private set; }

        public AppState Load()
        {
            // A backup or virus scan may hold the file for a moment, above all just after sign-in.
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    return LoadOnce();
                }
                catch (Exception problem)
                {
                    if (!(problem is IOException || problem is UnauthorizedAccessException)) throw;
                    if (attempt < OpenAttempts)
                    {
                        Thread.Sleep(RetryDelayMs);
                        continue;
                    }
                    unread = true;
                    Problem = "Your profiles could not be read, because another program is using the settings file. "
                        + "Changes are not saved until you restart GammaNut.";
                    return new AppState();
                }
            }
        }

        private AppState LoadOnce()
        {
            if (!File.Exists(path)) return new AppState();
            try
            {
                return AppState.FromText(ReadFile(path));
            }
            catch (ProfileFormatException)
            {
                string copy = path + ".damaged-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt";
                File.Copy(path, copy, true);
                DamagedCopy = copy;
                return new AppState();
            }
        }

        /// <summary>False after a failed load. Saving would then replace profiles that nobody has seen.</summary>
        public bool CanSave
        {
            get { return !unread; }
        }

        /// <summary>Returns false, with the reason in <see cref="Problem"/>, when the file cannot be written.</summary>
        public bool Save(AppState state)
        {
            if (unread) return false;
            try
            {
                WriteFile(path, state.ToText());
                Problem = null;
                return true;
            }
            catch (IOException problem)
            {
                Problem = "Your changes are not saved. " + problem.Message;
            }
            catch (UnauthorizedAccessException problem)
            {
                Problem = "Your changes are not saved. " + problem.Message;
            }
            return false;
        }

        public static string ReadFile(string path)
        {
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                return SectionedText.ReadLimited(stream);
            }
        }

        /// <summary>Writes a complete file next to the target and swaps it in, so a crash cannot leave half a file.</summary>
        private static void WriteFile(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            // The byte order mark makes older Notepad versions show accented names correctly.
            File.WriteAllText(temporary, text, new UTF8Encoding(true));
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }
    }
}
