using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Reyvu.Core;

namespace Reyvu.UI;

public sealed record MonitorDisplayInfo(
    string DeviceName,
    int Width,
    int Height,
    int RefreshHz,
    bool IsPrimary,
    bool HdrSupported = false,
    bool HdrEnabled = false,
    DisplayHdrStatus HdrStatus = DisplayHdrStatus.Unsupported,
    double ExactRefreshHz = 0);

public static class DisplayMonitorInfo
{
    const uint MONITOR_DEFAULTTONEAREST = 2;
    const uint MONITORINFOF_PRIMARY = 1;
    const int ENUM_CURRENT_SETTINGS = -1;
    const uint QDC_ONLY_ACTIVE_PATHS = 2;
    const int DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME = 1;
    const int DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO = 9;

    public static MonitorDisplayInfo QueryForWindow(Window? window)
    {
        if (window == null)
            return new MonitorDisplayInfo("", 0, 0, 60, true);

        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
            return new MonitorDisplayInfo("", 0, 0, 60, true);

        var mon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
        if (mon == IntPtr.Zero)
            return new MonitorDisplayInfo("", 0, 0, 60, true);

        var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
        if (!GetMonitorInfo(mon, ref mi))
            return new MonitorDisplayInfo("", 0, 0, 60, true);

        var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
        int hz = 60;
        int w = mi.rcMonitor.Right - mi.rcMonitor.Left;
        int h = mi.rcMonitor.Bottom - mi.rcMonitor.Top;
        if (EnumDisplaySettings(mi.szDevice, ENUM_CURRENT_SETTINGS, ref dm))
        {
            if (dm.dmDisplayFrequency > 1) hz = dm.dmDisplayFrequency;
            if (dm.dmPelsWidth > 0) w = dm.dmPelsWidth;
            if (dm.dmPelsHeight > 0) h = dm.dmPelsHeight;
        }

        var (hdrSupported, hdrEnabled, exactHz) = QueryDisplayPathInfo(mi.szDevice ?? "");
        var hdrStatus = VideoEnhancementPlanner.ClassifyDisplayHdr(hdrSupported, hdrEnabled);
        double resolvedExactHz = exactHz >= 23.0 && exactHz <= 500.0 ? exactHz : hz;
        int resolvedHz = exactHz >= 23.0 && exactHz <= 500.0 ? (int)Math.Round(exactHz) : hz;

        return new MonitorDisplayInfo(
            mi.szDevice ?? "",
            w,
            h,
            resolvedHz,
            (mi.dwFlags & MONITORINFOF_PRIMARY) != 0,
            hdrSupported,
            hdrEnabled,
            hdrStatus,
            resolvedExactHz);
    }

    static (bool Supported, bool Enabled, double ExactHz) QueryDisplayPathInfo(string gdiDeviceName)
    {
        if (string.IsNullOrWhiteSpace(gdiDeviceName)) return (false, false, 0);
        try
        {
            if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out uint np, out uint nm) != 0 || np == 0)
                return (false, false, 0);

            var paths = new DISPLAYCONFIG_PATH_INFO[np];
            var modes = new DISPLAYCONFIG_MODE_INFO[nm];
            if (QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref np, paths, ref nm, modes, IntPtr.Zero) != 0)
                return (false, false, 0);

            for (int i = 0; i < np; i++)
            {
                var src = new DISPLAYCONFIG_SOURCE_DEVICE_NAME();
                src.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
                src.header.size = (uint)Marshal.SizeOf<DISPLAYCONFIG_SOURCE_DEVICE_NAME>();
                src.header.adapterId = paths[i].sourceInfo.adapterId;
                src.header.id = paths[i].sourceInfo.id;
                if (DisplayConfigGetDeviceInfo(ref src) != 0) continue;
                if (!string.Equals(src.viewGdiDeviceName, gdiDeviceName, StringComparison.OrdinalIgnoreCase))
                    continue;

                double exactHz = 0;
                var rr = paths[i].targetInfo.refreshRate;
                if (rr.Numerator > 0 && rr.Denominator > 0)
                {
                    double computed = (double)rr.Numerator / rr.Denominator;
                    if (double.IsFinite(computed) && computed is >= 23.0 and <= 500.0)
                        exactHz = computed;
                }

                var adv = new DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO();
                adv.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO;
                adv.header.size = (uint)Marshal.SizeOf<DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO>();
                adv.header.adapterId = paths[i].targetInfo.adapterId;
                adv.header.id = paths[i].targetInfo.id;
                if (DisplayConfigGetDeviceInfo(ref adv) != 0) return (false, false, exactHz);

                bool supported = (adv.value & 1u) != 0;
                bool enabled = (adv.value & 2u) != 0;
                return (supported, enabled, exactHz);
            }
        }
        catch { }
        return (false, false, 0);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    struct LUID { public uint LowPart; public int HighPart; }

    [StructLayout(LayoutKind.Sequential)]
    struct DISPLAYCONFIG_PATH_SOURCE_INFO { public LUID adapterId; public uint id; public uint modeInfoIdx; public uint statusFlags; }

    [StructLayout(LayoutKind.Sequential)]
    struct DISPLAYCONFIG_RATIONAL { public uint Numerator; public uint Denominator; }

    [StructLayout(LayoutKind.Sequential)]
    struct DISPLAYCONFIG_PATH_TARGET_INFO
    {
        public LUID adapterId; public uint id; public uint modeInfoIdx;
        public uint outputTechnology; public uint rotation; public uint scaling;
        public DISPLAYCONFIG_RATIONAL refreshRate; public uint scanLineOrdering;
        public int targetAvailable; public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct DISPLAYCONFIG_PATH_INFO { public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo; public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo; public uint flags; }

    [StructLayout(LayoutKind.Sequential)]
    struct DISPLAYCONFIG_MODE_INFO { public uint infoType; public uint id; public LUID adapterId; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 48)] public byte[] data; }

    [StructLayout(LayoutKind.Sequential)]
    struct DISPLAYCONFIG_DEVICE_INFO_HEADER { public int type; public uint size; public LUID adapterId; public uint id; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DISPLAYCONFIG_SOURCE_DEVICE_NAME
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string viewGdiDeviceName;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        public uint value;
        public uint colorEncoding;
        public uint bitsPerColorChannel;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
    }

    [DllImport("user32.dll")]
    static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

    [DllImport("user32.dll")]
    static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

    [DllImport("user32.dll")]
    static extern int QueryDisplayConfig(uint flags, ref uint numPathArrayElements, [Out] DISPLAYCONFIG_PATH_INFO[] pathArray, ref uint numModeInfoArrayElements, [Out] DISPLAYCONFIG_MODE_INFO[] modeInfoArray, IntPtr currentTopologyId);

    [DllImport("user32.dll")]
    static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_SOURCE_DEVICE_NAME requestPacket);

    [DllImport("user32.dll")]
    static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO requestPacket);
}
