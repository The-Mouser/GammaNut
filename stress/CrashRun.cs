using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using GammaNut.Core;

namespace GammaNut.App
{
    /// <summary>
    /// Ends the real GammaNut.exe the hard way, as a system crash would, and prints which profile the next
    /// starts bring back. The stream deck connection tells which profile is active, and the log of the stand-in
    /// NVIDIA library tells what reached the driver.
    /// </summary>
    internal static class CrashRun
    {
        private static readonly string Settings = Path.Combine(Program.DataFolder, "settings.txt");
        private static readonly string Mark = Path.Combine(Program.DataFolder, "starting.txt");
        private static readonly string Log = Path.Combine(Path.GetTempPath(), "nvapi-calls.txt");
        private static string program;

        /// <param name="test">Which of the four crashes to try.</param>
        public static int Run(string path, string test)
        {
            program = path;
            Directory.CreateDirectory(Program.DataFolder);
            switch (test)
            {
                case "after-start": CrashAfterStart(); return 0;
                case "late": LateCrash(); return 0;
                case "driver-call": CrashInDriverCall(); return 0;
                case "driver-start": CrashInDriverStart(); return 0;
                default: return 4;
            }
        }

        private static void CrashAfterStart()
        {
            UseProfileOne();
            Process app = Start("", null);
            Console.WriteLine("CRASH profile 1 at start: active " + Active(null) + ", mark " + WaitForMark(5000));
            Kill(app);
            app = Start("", null);
            Console.WriteLine("CRASH next start: active " + Active(null) + " (0 expected)");
            // A calm end: the user looks at the window, changes nothing and leaves it.
            Thread.Sleep(3000);
            Kill(app);
            app = Start("", null);
            Console.WriteLine("CRASH start after that: active " + Active(null) + " (0 expected, nobody picked the profile again)");
            Kill(app);
        }

        private static void LateCrash()
        {
            UseProfileOne();
            Process app = Start("", null);
            Active(null);
            Thread.Sleep(32000);
            Console.WriteLine("LATE CRASH mark after a calm half minute: " + (File.Exists(Mark) ? "still there" : "gone") + " (gone expected)");
            Active("SWITCH 2\n");
            Thread.Sleep(1000);
            Console.WriteLine("LATE CRASH mark after a later switch: " + (File.Exists(Mark) ? "set" : "not set") + " (set expected)");
            Kill(app);
            app = Start("", null);
            Console.WriteLine("LATE CRASH next start: active " + Active(null) + " (0 expected)");
            Kill(app);
            app = Start("", null);
            Console.WriteLine("LATE CRASH start after that: active " + Active(null) + " (0 expected)");
            Kill(app);
        }

        /// <summary>Changing the vibrance takes the system down every time. Only the first start may try it.</summary>
        private static void CrashInDriverCall()
        {
            UseProfileOne();
            for (int i = 1; i <= 3; i++)
            {
                Process app = Start("", "vibrance");
                bool crashed = app.WaitForExit(4000);
                Console.WriteLine("DRIVER CALL CRASH start " + i + ": " + (crashed ? "crashed" : "runs") + (i == 1 ? " (crash expected)" : " (runs expected)"));
                if (!crashed) Kill(app);
            }
        }

        /// <summary>Just starting the NVIDIA library takes the system down. Windows starts the app at every sign-in.</summary>
        private static void CrashInDriverStart()
        {
            UseProfileOne();
            for (int i = 1; i <= 3; i++)
            {
                File.Delete(Log);
                Stopwatch time = Stopwatch.StartNew();
                Process app = Start("--tray", "start");
                bool crashed = app.WaitForExit(14000);
                Console.WriteLine("DRIVER START CRASH sign-in " + i + ": " + (crashed ? "crashed after " + time.ElapsedMilliseconds + " ms" : "runs")
                    + ", driver started " + Count("start") + " time(s), mark " + (File.Exists(Mark) ? "set" : "not set"));
                if (!crashed) Kill(app);
            }
        }

        private static void UseProfileOne()
        {
            File.Delete(Mark);
            AppState state = new AppState();
            ColorSettings colors = new ColorSettings(ChannelSettings.Default, ChannelSettings.Default, ChannelSettings.Default, 70, 0);
            state.Put(new Profile { Slot = 1, Name = "One", Settings = colors });
            state.Put(new Profile { Slot = 2, Name = "Two" });
            state.Get(2).Settings = new ColorSettings(new ChannelSettings(60, 50, 120), ChannelSettings.Default, ChannelSettings.Default, 60, 0);
            state.Current.ActiveSlot = 1;
            if (!new ProfileStore(Settings).Save(state)) throw new IOException("The test settings were not saved.");
        }

        /// <param name="crash">The driver call that ends the app, or null.</param>
        private static Process Start(string arguments, string crash)
        {
            ProcessStartInfo info = new ProcessStartInfo(program, arguments) { UseShellExecute = false };
            info.EnvironmentVariables["NVAPI_LOG"] = Log;
            if (crash != null) info.EnvironmentVariables["NVAPI_CRASH"] = crash;
            return Process.Start(info);
        }

        private static void Kill(Process app)
        {
            Thread.Sleep(1000);
            app.Kill();
            app.WaitForExit();
            app.Dispose();
        }

        private static int Count(string call)
        {
            if (!File.Exists(Log)) return 0;
            return new List<string>(File.ReadAllLines(Log)).FindAll(delegate(string line) { return line.StartsWith(call + " "); }).Count;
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
                byte[] bytes = Encoding.ASCII.GetBytes(command);
                pipe.Write(bytes, 0, bytes.Length);
                return reader.ReadLine().Split('\t')[2];
            }
        }
    }
}
