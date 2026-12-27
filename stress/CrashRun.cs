using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using GammaNut.Core;

namespace GammaNut.App
{
    /// <summary>
    /// Ends the real GammaNut.exe the hard way, as a system crash would, and prints which profile the next
    /// starts bring back. The stream deck connection tells which profile is active.
    /// </summary>
    internal static class CrashRun
    {
        private static readonly string Settings = Path.Combine(Program.DataFolder, "settings.txt");
        private static readonly string Mark = Path.Combine(Program.DataFolder, "starting.txt");
        private static string program;

        public static int Run(string path)
        {
            program = path;
            AppState state = new AppState();
            state.Put(new Profile { Slot = 1, Name = "One" });
            state.Put(new Profile { Slot = 2, Name = "Two" });
            state.Current.ActiveSlot = 1;
            new ProfileStore(Settings).Save(state);

            Process app = Start("");
            Console.WriteLine("CRASH profile 1 at start: active " + Active(null) + ", mark " + WaitForMark(5000));
            Kill(app);
            app = Start("");
            Console.WriteLine("CRASH next start: active " + Active(null) + " (0 expected)");
            // A calm end: the user looks at the window, changes nothing and leaves it.
            Thread.Sleep(3000);
            Kill(app);
            app = Start("");
            Console.WriteLine("CRASH start after that: active " + Active(null) + " (0 expected, nobody picked the profile again)");
            Kill(app);
            File.Delete(Mark);

            app = Start("--tray");
            Console.WriteLine("SIGN-IN first driver write: " + WaitForMark(20000));
            Thread.Sleep(31000);
            Console.WriteLine("LATE CRASH mark after a calm half minute: " + (File.Exists(Mark) ? "still there" : "gone"));
            Active("SWITCH 2\n");
            Thread.Sleep(2000);
            Console.WriteLine("LATE CRASH mark after a later switch: " + (File.Exists(Mark) ? "set" : "not set"));
            Kill(app);
            app = Start("");
            Console.WriteLine("LATE CRASH next start: active " + Active(null) + " (0 means it was left off)");
            Kill(app);
            app = Start("");
            Console.WriteLine("LATE CRASH start after that: active " + Active(null));
            Kill(app);
            return 0;
        }

        private static Process Start(string arguments)
        {
            return Process.Start(new ProcessStartInfo(program, arguments) { UseShellExecute = false });
        }

        private static void Kill(Process app)
        {
            Thread.Sleep(1000);
            app.Kill();
            app.WaitForExit();
            app.Dispose();
        }

        private static string WaitForMark(int milliseconds)
        {
            Stopwatch time = Stopwatch.StartNew();
            while (time.ElapsedMilliseconds < milliseconds)
            {
                if (File.Exists(Mark)) return "set after " + time.ElapsedMilliseconds + " ms";
                Thread.Sleep(20);
            }
            return "not set in " + milliseconds + " ms";
        }

        /// <summary>Reads the active slot, after sending a command if there is one.</summary>
        private static string Active(string command)
        {
            using (NamedPipeClientStream pipe = new NamedPipeClientStream(".",
                "GammaNut-" + Environment.UserName.ToLowerInvariant(), PipeDirection.InOut))
            {
                pipe.Connect(10000);
                StreamReader reader = new StreamReader(pipe);
                string slot = reader.ReadLine().Split('\t')[2];
                if (command == null) return slot;
                byte[] bytes = System.Text.Encoding.ASCII.GetBytes(command);
                pipe.Write(bytes, 0, bytes.Length);
                return reader.ReadLine().Split('\t')[2];
            }
        }
    }
}
