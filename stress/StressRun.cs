using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using GammaNut.Core;

namespace GammaNut.App
{
    /// <summary>
    /// Drives the real app on a throwaway Windows machine and prints what it does to the system: leaked
    /// handles, driver calls that never stop, and error boxes that come back. It changes screen colours and
    /// writes GammaNut's settings folder, so it refuses to run where GammaNut has already been used.
    /// </summary>
    internal static class StressRun
    {
        private const int WmHotkey = 0x0312;
        private const int WmClose = 0x0010;
        private static int boxes;
        private static CountingDriver driver;

        /// <summary>Passes everything on to the real driver, counts the writes, and fails on request.</summary>
        private sealed class CountingDriver : IDisplayDriver
        {
            private readonly IDisplayDriver real;
            public int Writes;
            public bool Fails;

            public CountingDriver(IDisplayDriver real) { this.real = real; }
            public System.Collections.Generic.IList<DisplayInfo> GetDisplays() { return real.GetDisplays(); }
            public bool HasCurve(DisplayInfo display, ColorSettings settings) { return real.HasCurve(display, settings); }
            public ApplyProblems Apply(DisplayInfo display, ColorSettings settings, bool withCurve)
            {
                Writes++;
                if (Fails) throw new InvalidOperationException("simulated failure");
                return real.Apply(display, settings, withCurve);
            }
        }

        [STAThread]
        private static int Main(string[] arguments)
        {
            if (Directory.Exists(Program.DataFolder))
            {
                Console.WriteLine("GammaNut has settings on this PC. Run this on a throwaway machine only.");
                return 2;
            }
            if (arguments.Length == 1) return CrashRun.Run(arguments[0]);

            MethodInfo report = typeof(Program).GetMethod("Report", BindingFlags.NonPublic | BindingFlags.Static);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                report.Invoke(null, new object[] { e.Exception });
            };
            Thread closer = new Thread(CloseBoxes) { IsBackground = true };
            closer.Start();

            AppController app = new AppController(0xC123, false);
            // As in Program.Main, so that an error stops the timers.
            typeof(Program).GetField("controller", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, app);
            driver = new CountingDriver((IDisplayDriver)Field(app, "driver"));
            typeof(ProfileSwitcher).GetField("driver", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(Switcher(app), driver);
            for (int i = 0; i < 10; i++) app.AddProfile();
            Console.WriteLine(app.DescribeSystem());

            Switching(app);
            LockedPc(app);
            HotkeyFlood(app);
            PluginFlood(app);
            RepairLoop(app);
            LockedSettings(app);
            RepeatedErrors(app);
            app.Dispose();
            return 0;
        }

        private static void Switching(AppController app)
        {
            Edit(app, 5000);
            Console.WriteLine("SWITCHING before " + Usage());
            Console.WriteLine("SWITCHING " + Edit(app, 15000) + " edits, each with a switch, in 15 s");
            Console.WriteLine("SWITCHING after  " + Usage());
        }

        /// <summary>Edits and switches as fast as the app allows. Returns how many times it managed.</summary>
        private static int Edit(AppController app, int milliseconds)
        {
            Stopwatch time = Stopwatch.StartNew();
            int i = 0;
            for (; time.ElapsedMilliseconds < milliseconds; i++)
            {
                app.Preview(new ColorSettings(new ChannelSettings(i % 101, 50, 100), ChannelSettings.Default,
                    ChannelSettings.Default, i % 101, i % 360));
                app.Activate(1 + i % 10);
                Application.DoEvents();
            }
            return i;
        }

        /// <summary>A stuck macro key: Windows queues every press, and each one reaches the driver.</summary>
        private static void HotkeyFlood(AppController app)
        {
            driver.Writes = 0;
            IntPtr window = ((NativeWindow)Field(app, "hotkeys")).Handle;
            for (int i = 0; i < 300; i++) PostMessage(window, WmHotkey, new IntPtr(1 + i % 10), IntPtr.Zero);
            Stopwatch time = Stopwatch.StartNew();
            Application.DoEvents();
            long handled = time.ElapsedMilliseconds;
            Pump(2000);
            Console.WriteLine("HOTKEYS 300 queued presses caused " + driver.Writes + " monitor writes and were handled in " + handled
                + " ms, profile " + app.State.ActiveSlot + " is active (10 expected)");
        }

        /// <summary>The same through the stream deck connection.</summary>
        private static void PluginFlood(AppController app)
        {
            using (NamedPipeClientStream pipe = new NamedPipeClientStream(".",
                "GammaNut-" + Environment.UserName.ToLowerInvariant(), PipeDirection.InOut, PipeOptions.Asynchronous))
            {
                pipe.Connect(2000);
                Pump(200);
                StringBuilder presses = new StringBuilder();
                for (int i = 0; i < 300; i++) presses.Append("SWITCH ").Append(1 + i % 10).Append('\n');
                byte[] bytes = Encoding.ASCII.GetBytes(presses.ToString());
                app.Activate(1);
                Pump(200);
                driver.Writes = 0;
                pipe.BeginWrite(bytes, 0, bytes.Length, null, null);
                // Every press changes the profile, and the last one is for slot 10.
                Pump(4000);
                Console.WriteLine("PLUGIN 300 queued presses caused " + driver.Writes + " monitor writes, profile "
                    + app.State.ActiveSlot + " is active (10 expected)");
            }
        }

        /// <summary>Locks the PC as far as the app can tell, presses a stream deck key, and unlocks it again.</summary>
        private static void LockedPc(AppController app)
        {
            Pump(200);
            object gate = Field(app, "gate");
            gate.GetType().GetMethod("Leave").Invoke(gate, new object[] { Away.Locked });
            driver.Writes = 0;
            MethodInfo plugin = typeof(AppController).GetMethod("RunPluginCommand", BindingFlags.NonPublic | BindingFlags.Instance);
            plugin.Invoke(app, new object[] { PluginCommand.Switch, 3 });
            plugin.Invoke(app, new object[] { PluginCommand.Switch, 4 });
            Pump(2500);
            int locked = driver.Writes;
            gate.GetType().GetMethod("Return").Invoke(gate, new object[] { Away.Locked });
            Pump(1000);
            int settling = driver.Writes;
            Pump(1000);
            Console.WriteLine("LOCKED PC writes while locked " + locked + ", while settling " + settling + ", after " + driver.Writes
                + " on " + app.Displays.Count + " monitor(s), profile " + app.State.ActiveSlot + " is active (4 expected)");
        }

        private static void RepairLoop(AppController app)
        {
            app.Activate(1);
            int repaired = 0;
            Pump(200);
            for (int i = 0; i < 100; i++) repaired += Switcher(app).RepairIfChanged();
            Console.WriteLine("REPAIR last result " + app.Problems + ", 100 checks caused " + repaired + " rewrites on "
                + app.Displays.Count + " monitor(s)");
        }

        private static void LockedSettings(AppController app)
        {
            Pump(1500);
            string path = Path.Combine(Program.DataFolder, "settings.txt");
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                boxes = 0;
                for (int i = 0; i < 3; i++)
                {
                    app.SaveSoon();
                    Pump(1200);
                }
                Console.WriteLine("LOCKED FILE three saves showed " + boxes + " error boxes");
                Console.WriteLine("LOCKED FILE files in the settings folder: "
                    + string.Join(", ", Array.ConvertAll(Directory.GetFiles(Program.DataFolder), new Converter<string, string>(Path.GetFileName))));
                try
                {
                    using (new AppController(0xC123, true)) Console.WriteLine("LOCKED FILE the app still starts");
                }
                catch (Exception problem)
                {
                    Console.WriteLine("LOCKED FILE the app cannot start: " + problem.GetType().Name);
                }
            }
        }

        private static void RepeatedErrors(AppController app)
        {
            app.Preview(ColorSettings.Default);
            app.Preview(new ColorSettings(ChannelSettings.Default, ChannelSettings.Default, ChannelSettings.Default, 60, 0));
            driver.Fails = true;
            boxes = 0;
            Pump(5000);
            driver.Fails = false;
            Console.WriteLine("ERRORS one failed edit showed " + boxes + " error boxes in 5 seconds");
        }

        private static ProfileSwitcher Switcher(AppController app)
        {
            return (ProfileSwitcher)Field(app, "switcher");
        }

        private static object Field(object owner, string name)
        {
            return owner.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(owner);
        }

        private static void Pump(int milliseconds)
        {
            Stopwatch time = Stopwatch.StartNew();
            while (time.ElapsedMilliseconds < milliseconds)
            {
                Application.DoEvents();
                Thread.Sleep(5);
            }
        }

        private static string Usage()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            using (Process self = Process.GetCurrentProcess())
            {
                return "GDI " + GetGuiResources(self.Handle, 0) + ", USER " + GetGuiResources(self.Handle, 1)
                    + ", handles " + self.HandleCount + ", memory " + self.PrivateMemorySize64 / 1048576 + " MB";
            }
        }

        private static void CloseBoxes()
        {
            uint own = (uint)Process.GetCurrentProcess().Id;
            while (true)
            {
                Thread.Sleep(20);
                IntPtr box = IntPtr.Zero;
                while ((box = FindWindowEx(IntPtr.Zero, box, "#32770", "GammaNut")) != IntPtr.Zero)
                {
                    uint process;
                    GetWindowThreadProcessId(box, out process);
                    if (process != own || !IsWindowVisible(box)) continue;
                    PostMessage(box, WmClose, IntPtr.Zero, IntPtr.Zero);
                    for (int i = 0; i < 100 && IsWindow(box); i++) Thread.Sleep(10);
                    boxes++;
                    break;
                }
            }
        }

        [DllImport("user32.dll")] private static extern int GetGuiResources(IntPtr process, int kind);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string kind, string title);
    }
}
