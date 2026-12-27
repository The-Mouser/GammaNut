using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace GammaNut.Driver
{
    /// <summary>
    /// The few NVAPI calls that GammaNut needs. nvapi64.dll ships with every NVIDIA driver and exports one
    /// function, nvapi_QueryInterface, which returns the address of any other function from its identifier.
    /// Digital vibrance (DVC) and hue are not in NVIDIA's public header; the identifiers and structures are
    /// the ones long used by open source tools such as NvAPIWrapper. Every call is therefore treated as
    /// something that a future driver may stop offering.
    /// </summary>
    internal sealed class NvApi
    {
        private const int Ok = 0;
        private const int MaxDisplays = 128;
        private const int MaxCards = 64;
        private const string FileName = "nvapi64.dll";

        private readonly EnumDisplay enumDisplay;
        private readonly GetDisplayName getDisplayName;
        private readonly GetDvcEx getDvcEx;
        private readonly SetDvcEx setDvcEx;
        private readonly GetDvc getDvc;
        private readonly SetDvc setDvc;
        private readonly GetHue getHue;
        private readonly SetHue setHue;
        private readonly GetDriverVersion getDriverVersion;

        private NvApi()
        {
            enumDisplay = Load<EnumDisplay>(0x9ABDD40D);
            getDisplayName = Load<GetDisplayName>(0x22A78B05);
            getDvcEx = Load<GetDvcEx>(0x0E45002D);
            setDvcEx = Load<SetDvcEx>(0x4A82C2B1);
            getDvc = Load<GetDvc>(0x4085DE45);
            setDvc = Load<SetDvc>(0x172409B4);
            getHue = Load<GetHue>(0x95B64341);
            setHue = Load<SetHue>(0xF5A0F22C);
            getDriverVersion = Load<GetDriverVersion>(0x2926AAAD);
        }

        public static bool IsInstalled
        {
            get { return File.Exists(Path.Combine(Environment.SystemDirectory, FileName)); }
        }

        /// <summary>Returns null, with the reason, when the PC has no NVIDIA card with a working driver.</summary>
        public static NvApi TryLoad(out string problem)
        {
            try
            {
                Initialize initialize = Load<Initialize>(0x0150E828);
                int status = initialize == null ? -1 : initialize();
                if (status != Ok)
                {
                    problem = "the NVIDIA driver did not start, status " + status;
                    return null;
                }
                EnumPhysicalGpus enumCards = Load<EnumPhysicalGpus>(0xE5AC921F);
                uint cards = 0;
                status = enumCards == null ? -1 : enumCards(new IntPtr[MaxCards], out cards);
                problem = status == Ok && cards > 0 ? null : "the NVIDIA driver found no card, status " + status;
                return problem == null ? new NvApi() : null;
            }
            catch (DllNotFoundException)
            {
                problem = "no NVIDIA driver is installed";
            }
            catch (EntryPointNotFoundException)
            {
                problem = "the NVIDIA driver is not complete";
            }
            catch (BadImageFormatException)
            {
                problem = "the NVIDIA driver could not be loaded";
            }
            return null;
        }

        public string DriverVersion
        {
            get
            {
                uint version;
                StringBuilder branch = new StringBuilder(64);
                if (getDriverVersion == null || getDriverVersion(out version, branch) != Ok) return "unknown";
                return (version / 100) + "." + (version % 100).ToString("00") + " (" + branch + ")";
            }
        }

        /// <summary>
        /// Finds the driver's handle for a Windows display name. Handles go stale whenever a monitor is added
        /// or a mode changes, so callers ask each time rather than keep one.
        /// </summary>
        public bool TryFindDisplay(string deviceName, out IntPtr display)
        {
            display = IntPtr.Zero;
            if (enumDisplay == null || getDisplayName == null) return false;
            for (int i = 0; i < MaxDisplays; i++)
            {
                IntPtr candidate;
                if (enumDisplay(i, out candidate) != Ok) return false;
                StringBuilder name = new StringBuilder(64);
                if (getDisplayName(candidate, name) == Ok
                    && string.Equals(name.ToString(), deviceName, StringComparison.OrdinalIgnoreCase))
                {
                    display = candidate;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Reads the vibrance level and its limits. The extended call also reaches below the default, down to
        /// greyscale. The older call only knows the upper half of the slider, so its minimum is the default.
        /// </summary>
        public bool TryGetVibrance(IntPtr display, out VibranceLevel level)
        {
            level = new VibranceLevel();
            if (getDvcEx != null && setDvcEx != null)
            {
                DvcInfoEx info = new DvcInfoEx { Version = StructVersion(typeof(DvcInfoEx)) };
                if (getDvcEx(display, 0, ref info) == Ok && info.Max > info.Min
                    && info.Default >= info.Min && info.Default <= info.Max)
                {
                    level = new VibranceLevel(info.Current, info.Min, info.Max, info.Default, true);
                    return true;
                }
            }
            if (getDvc != null && setDvc != null)
            {
                DvcInfo info = new DvcInfo { Version = StructVersion(typeof(DvcInfo)) };
                if (getDvc(display, 0, ref info) == Ok && info.Max > info.Min)
                {
                    level = new VibranceLevel(info.Current, info.Min, info.Max, info.Min, false);
                    return true;
                }
            }
            return false;
        }

        public bool SetVibrance(IntPtr display, VibranceLevel limits, int level)
        {
            if (!limits.Extended) return setDvc(display, 0, level) == Ok;
            DvcInfoEx info = new DvcInfoEx
            {
                Version = StructVersion(typeof(DvcInfoEx)),
                Current = level,
                Min = limits.Min,
                Max = limits.Max,
                Default = limits.Default
            };
            return setDvcEx(display, 0, ref info) == Ok;
        }

        public bool TryGetHue(IntPtr display, out int angle)
        {
            angle = 0;
            if (getHue == null || setHue == null) return false;
            HueInfo info = new HueInfo { Version = StructVersion(typeof(HueInfo)) };
            if (getHue(display, 0, ref info) != Ok) return false;
            angle = info.Current;
            return true;
        }

        public bool SetHueAngle(IntPtr display, int angle)
        {
            return setHue != null && setHue(display, 0, angle) == Ok;
        }

        /// <summary>NVAPI structures begin with their own size and, in the upper half, a revision number.</summary>
        private static uint StructVersion(Type type)
        {
            return (uint)Marshal.SizeOf(type) | (1u << 16);
        }

        private static T Load<T>(uint id) where T : class
        {
            IntPtr address = QueryInterface(id);
            return address == IntPtr.Zero ? null : (T)(object)Marshal.GetDelegateForFunctionPointer(address, typeof(T));
        }

        // Only System32 is searched, so a file dropped beside the app cannot pose as the driver.
        [DllImport(FileName, EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr QueryInterface(uint id);

        [StructLayout(LayoutKind.Sequential)]
        private struct DvcInfo
        {
            public uint Version;
            public int Current;
            public int Min;
            public int Max;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DvcInfoEx
        {
            public uint Version;
            public int Current;
            public int Min;
            public int Max;
            public int Default;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HueInfo
        {
            public uint Version;
            public int Current;
            public int Default;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int Initialize();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int EnumPhysicalGpus([Out, MarshalAs(UnmanagedType.LPArray, SizeConst = MaxCards)] IntPtr[] cards, out uint count);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int EnumDisplay(int index, out IntPtr display);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        private delegate int GetDisplayName(IntPtr display, StringBuilder name);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        private delegate int GetDriverVersion(out uint version, StringBuilder branch);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int GetDvc(IntPtr display, uint output, ref DvcInfo info);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SetDvc(IntPtr display, uint output, int level);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int GetDvcEx(IntPtr display, uint output, ref DvcInfoEx info);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SetDvcEx(IntPtr display, uint output, ref DvcInfoEx info);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int GetHue(IntPtr display, uint output, ref HueInfo info);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SetHue(IntPtr display, uint output, int angle);
    }
}
