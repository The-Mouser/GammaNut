using System;
using System.IO;
using System.Text;

namespace GammaNut.Core
{
    /// <summary>Loads and saves the settings file.</summary>
    public sealed class ProfileStore
    {
        public const int SlotCount = 10;

        private readonly string path;

        public ProfileStore(string path)
        {
            this.path = path;
        }

        /// <summary>Set when a damaged settings file was put aside, so the app can say so.</summary>
        public string DamagedCopy { get; private set; }

        public AppState Load()
        {
            if (!File.Exists(path)) return new AppState();
            try
            {
                return AppState.FromText(ReadFile(path));
            }
            catch (ProfileFormatException)
            {
                DamagedCopy = path + ".damaged-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt";
                File.Copy(path, DamagedCopy, true);
                return new AppState();
            }
        }

        public void Save(AppState state)
        {
            WriteFile(path, state.ToText());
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
