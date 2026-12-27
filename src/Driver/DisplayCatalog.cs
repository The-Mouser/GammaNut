using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using GammaNut.Core;

namespace GammaNut.Driver
{
    /// <summary>Lists the active monitors, with the names people know them by and whether HDR is on.</summary>
    internal static class DisplayCatalog
    {
        private const int DisplayActive = 1;
        private const int DisplayPrimary = 4;
        private const uint UseInterfaceName = 1;
        private const uint OnlyActivePaths = 2;

        private const int GetSourceName = 1;
        private const int GetTargetName = 2;
        private const int GetAdvancedColor = 9;

        public static List<DisplayInfo> List()
        {
            List<DisplayInfo> displays = new List<DisplayInfo>();
            DisplayDevice adapter = NewDevice();
            for (uint i = 0; EnumDisplayDevices(null, i, ref adapter, 0); i++, adapter = NewDevice())
            {
                if ((adapter.StateFlags & DisplayActive) == 0) continue;
                DisplayDevice monitor = NewDevice();
                bool found = EnumDisplayDevices(adapter.DeviceName, 0, ref monitor, UseInterfaceName);
                displays.Add(new DisplayInfo
                {
                    DeviceName = adapter.DeviceName,
                    Id = found && !string.IsNullOrEmpty(monitor.DeviceId) ? monitor.DeviceId : adapter.DeviceName,
                    FriendlyName = found && !string.IsNullOrEmpty(monitor.DeviceString)
                        ? monitor.DeviceString
                        : adapter.DeviceName.TrimStart('\\', '.'),
                    IsPrimary = (adapter.StateFlags & DisplayPrimary) != 0
                });
            }
            AddDetails(displays);
            return displays;
        }

        /// <summary>
        /// Fills in the model name from the monitor itself, and the HDR state. Both only improve what the
        /// user reads, so a failure here leaves the basic list as it is.
        /// </summary>
        private static void AddDetails(List<DisplayInfo> displays)
        {
            uint pathCount, modeCount;
            if (GetDisplayConfigBufferSizes(OnlyActivePaths, out pathCount, out modeCount) != 0) return;
            PathInfo[] paths = new PathInfo[pathCount];
            ModeInfo[] modes = new ModeInfo[modeCount];
            if (QueryDisplayConfig(OnlyActivePaths, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0) return;

            for (int i = 0; i < pathCount; i++)
            {
                SourceName source = new SourceName();
                source.Header = NewHeader(GetSourceName, typeof(SourceName), paths[i].SourceAdapter, paths[i].SourceId);
                if (DisplayConfigGetDeviceInfo(ref source) != 0) continue;

                DisplayInfo display = displays.Find(delegate(DisplayInfo d)
                {
                    return string.Equals(d.DeviceName, source.DeviceName, StringComparison.OrdinalIgnoreCase);
                });
                if (display == null) continue;

                TargetName target = new TargetName();
                target.Header = NewHeader(GetTargetName, typeof(TargetName), paths[i].TargetAdapter, paths[i].TargetId);
                if (DisplayConfigGetDeviceInfo(ref target) == 0 && !string.IsNullOrEmpty(target.FriendlyName))
                {
                    display.FriendlyName = target.FriendlyName;
                }

                AdvancedColor color = new AdvancedColor();
                color.Header = NewHeader(GetAdvancedColor, typeof(AdvancedColor), paths[i].TargetAdapter, paths[i].TargetId);
                if (DisplayConfigGetDeviceInfo(ref color) == 0)
                {
                    // Bit 1 is "advanced colour on". Bit 2 marks automatic colour management, which is not HDR.
                    display.IsHdr = (color.Flags & 2) != 0 && (color.Flags & 4) == 0;
                }
            }
        }

        private static DisplayDevice NewDevice()
        {
            return new DisplayDevice { Size = Marshal.SizeOf(typeof(DisplayDevice)) };
        }

        private static InfoHeader NewHeader(int type, Type structure, long adapter, uint id)
        {
            return new InfoHeader { Type = type, Size = Marshal.SizeOf(structure), Adapter = adapter, Id = id };
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice info, uint flags);

        [DllImport("user32.dll")]
        private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);

        [DllImport("user32.dll")]
        private static extern int QueryDisplayConfig(uint flags, ref uint pathCount, [Out] PathInfo[] paths,
            ref uint modeCount, [Out] ModeInfo[] modes, IntPtr topology);

        [DllImport("user32.dll")]
        private static extern int DisplayConfigGetDeviceInfo(ref SourceName info);

        [DllImport("user32.dll")]
        private static extern int DisplayConfigGetDeviceInfo(ref TargetName info);

        [DllImport("user32.dll")]
        private static extern int DisplayConfigGetDeviceInfo(ref AdvancedColor info);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DisplayDevice
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceId;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }

        // DISPLAYCONFIG_PATH_INFO, 72 bytes. Only the identifiers are needed. The adapter LUIDs are 8 bytes at
        // 4-byte alignment, hence Pack = 4.
        [StructLayout(LayoutKind.Explicit, Size = 72, Pack = 4)]
        private struct PathInfo
        {
            [FieldOffset(0)] public long SourceAdapter;
            [FieldOffset(8)] public uint SourceId;
            [FieldOffset(20)] public long TargetAdapter;
            [FieldOffset(28)] public uint TargetId;
        }

        // DISPLAYCONFIG_MODE_INFO, 64 bytes. Windows insists on filling it in, but nothing here is used.
        [StructLayout(LayoutKind.Explicit, Size = 64)]
        private struct ModeInfo
        {
            [FieldOffset(0)] public int Type;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct InfoHeader
        {
            public int Type;
            public int Size;
            public long Adapter;
            public uint Id;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4, CharSet = CharSet.Unicode)]
        private struct SourceName
        {
            public InfoHeader Header;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4, CharSet = CharSet.Unicode)]
        private struct TargetName
        {
            public InfoHeader Header;
            public uint Flags;
            public int OutputTechnology;
            public ushort ManufacturerId;
            public ushort ProductCode;
            public uint ConnectorInstance;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string FriendlyName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DevicePath;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct AdvancedColor
        {
            public InfoHeader Header;
            public uint Flags;
            public int Encoding;
            public int BitsPerChannel;
        }
    }
}
