using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Reyvu.Playback;

internal static unsafe class LibMpvNative
{
    public const int MPV_FORMAT_NONE = 0;
    public const int MPV_FORMAT_STRING = 1;
    public const int MPV_FORMAT_OSD_STRING = 2;
    public const int MPV_FORMAT_FLAG = 3;
    public const int MPV_FORMAT_INT64 = 4;
    public const int MPV_FORMAT_DOUBLE = 5;
    public const int MPV_FORMAT_NODE = 6;
    public const int MPV_FORMAT_NODE_ARRAY = 7;
    public const int MPV_FORMAT_NODE_MAP = 8;

    public const int MPV_EVENT_NONE = 0;
    public const int MPV_EVENT_SHUTDOWN = 1;
    public const int MPV_EVENT_LOG_MESSAGE = 2;
    public const int MPV_EVENT_START_FILE = 6;
    public const int MPV_EVENT_END_FILE = 7;
    public const int MPV_EVENT_FILE_LOADED = 8;
    public const int MPV_EVENT_VIDEO_RECONFIG = 17;
    public const int MPV_EVENT_AUDIO_RECONFIG = 18;
    public const int MPV_EVENT_PLAYBACK_RESTART = 21;
    public const int MPV_EVENT_PROPERTY_CHANGE = 22;

    public const int MPV_END_FILE_REASON_EOF = 0;
    public const int MPV_END_FILE_REASON_STOP = 2;
    public const int MPV_END_FILE_REASON_QUIT = 3;
    public const int MPV_END_FILE_REASON_ERROR = 4;
    public const int MPV_END_FILE_REASON_REDIRECT = 5;

    [StructLayout(LayoutKind.Sequential)]
    public struct MpvNode
    {
        public MpvNodeUnion U;
        public int Format;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct MpvNodeUnion
    {
        [FieldOffset(0)] public IntPtr StringPtr;
        [FieldOffset(0)] public int Flag;
        [FieldOffset(0)] public long Int64;
        [FieldOffset(0)] public double Double;
        [FieldOffset(0)] public IntPtr ListPtr;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MpvNodeList
    {
        public int Num;
        public IntPtr Values;
        public IntPtr Keys;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MpvEvent
    {
        public int EventId;
        public int Error;
        public ulong ReplyUserdata;
        public IntPtr Data;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MpvEventEndFile
    {
        public int Reason;
        public int Error;
        public long PlaylistEntryId;
        public long PlaylistInsertId;
        public int PlaylistInsertNumEntries;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MpvEventProperty
    {
        public IntPtr Name;
        public int Format;
        public IntPtr Data;
    }

    static readonly object LoadLock = new();
    static IntPtr _dllHandle;

    [DllImport("ucrtbase.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    static extern IntPtr setlocale(int category, string locale);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetDllDirectory(string lpPathName);

    [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr mpv_create();

    [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int mpv_initialize(IntPtr ctx);

    [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern void mpv_wakeup(IntPtr ctx);

    [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern void mpv_terminate_destroy(IntPtr ctx);

    [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int mpv_set_option(IntPtr ctx, byte* name, int format, void* data);

    [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int mpv_set_option_string(IntPtr ctx, byte* name, byte* data);

    [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int mpv_set_property(IntPtr ctx, byte* name, int format, void* data);

    [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int mpv_set_property_string(IntPtr ctx, byte* name, byte* data);

    [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int mpv_observe_property(IntPtr ctx, ulong replyUserdata, byte* name, int format);

    [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int mpv_command(IntPtr ctx, byte** args);

    [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr mpv_get_property_string(IntPtr ctx, byte* name);

    [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern int mpv_get_property(IntPtr ctx, byte* name, int format, void* data);

    [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern void mpv_free(IntPtr data);

    [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern void mpv_free_node_contents(MpvNode* node);

    [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern MpvEvent* mpv_wait_event(IntPtr ctx, double timeout);

    [DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr mpv_error_string(int error);

    public static bool TryResolveDllPath(out string path)
    {
        var envOverride = Environment.GetEnvironmentVariable("REYVU_MPV_DLL");
        if (!string.IsNullOrWhiteSpace(envOverride))
        {
            // When explicitly overridden (e.g. fallback verification), only honor that path.
            path = envOverride.Trim();
            return true;
        }

        string candidate1 = Path.Combine(AppContext.BaseDirectory, "libmpv", "win-x64", "libmpv-2.dll");
        if (File.Exists(candidate1)) { path = candidate1; return true; }

        string candidate2 = Path.Combine(AppContext.BaseDirectory, "libmpv-2.dll");
        if (File.Exists(candidate2)) { path = candidate2; return true; }

        path = "";
        return false;
    }

    public static void EnsureLoaded(string dllPath)
    {
        // LC_NUMERIC = 4 on Windows CRT; required for libmpv under tr-TR locale.
        setlocale(4, "C");

        lock (LoadLock)
        {
            if (_dllHandle != IntPtr.Zero) return;
            if (string.IsNullOrWhiteSpace(dllPath) || !File.Exists(dllPath))
                throw new FileNotFoundException($"libmpv-2.dll not found: {dllPath}", dllPath);

            var dir = Path.GetDirectoryName(dllPath);
            if (!string.IsNullOrEmpty(dir))
                SetDllDirectory(dir);
            _dllHandle = NativeLibrary.Load(dllPath);
        }
    }

    public static string ErrorString(int err)
    {
        var p = mpv_error_string(err);
        return p == IntPtr.Zero ? err.ToString() : Marshal.PtrToStringUTF8(p) ?? err.ToString();
    }

    public static int SetOptionString(IntPtr ctx, string name, string val)
    {
        var nb = Encoding.UTF8.GetBytes(name + "\0");
        var vb = Encoding.UTF8.GetBytes(val + "\0");
        fixed (byte* np = nb, vp = vb)
            return mpv_set_option_string(ctx, np, vp);
    }

    public static int SetOptionInt64(IntPtr ctx, string name, long val)
    {
        var nb = Encoding.UTF8.GetBytes(name + "\0");
        fixed (byte* np = nb)
            return mpv_set_option(ctx, np, MPV_FORMAT_INT64, &val);
    }

    public static int SetPropertyString(IntPtr ctx, string name, string val)
    {
        var nb = Encoding.UTF8.GetBytes(name + "\0");
        var vb = Encoding.UTF8.GetBytes(val + "\0");
        fixed (byte* np = nb, vp = vb)
            return mpv_set_property_string(ctx, np, vp);
    }

    public static int SetPropertyDouble(IntPtr ctx, string name, double val)
    {
        var nb = Encoding.UTF8.GetBytes(name + "\0");
        fixed (byte* np = nb)
            return mpv_set_property(ctx, np, MPV_FORMAT_DOUBLE, &val);
    }

    public static int SetPropertyInt64(IntPtr ctx, string name, long val)
    {
        var nb = Encoding.UTF8.GetBytes(name + "\0");
        fixed (byte* np = nb)
            return mpv_set_property(ctx, np, MPV_FORMAT_INT64, &val);
    }

    public static int SetPropertyFlag(IntPtr ctx, string name, bool val)
    {
        int flag = val ? 1 : 0;
        var nb = Encoding.UTF8.GetBytes(name + "\0");
        fixed (byte* np = nb)
            return mpv_set_property(ctx, np, MPV_FORMAT_FLAG, &flag);
    }

    public static int ObserveProperty(IntPtr ctx, ulong userdata, string name, int format)
    {
        var nb = Encoding.UTF8.GetBytes(name + "\0");
        fixed (byte* np = nb)
            return mpv_observe_property(ctx, userdata, np, format);
    }

    public static int Command(IntPtr ctx, params string[] args)
    {
        var buffers = new byte[args.Length][];
        for (int i = 0; i < args.Length; i++)
            buffers[i] = Encoding.UTF8.GetBytes(args[i] + "\0");

        var handles = new GCHandle[args.Length];
        var ptrs = stackalloc byte*[args.Length + 1];
        try
        {
            for (int i = 0; i < args.Length; i++)
            {
                handles[i] = GCHandle.Alloc(buffers[i], GCHandleType.Pinned);
                ptrs[i] = (byte*)handles[i].AddrOfPinnedObject();
            }
            ptrs[args.Length] = null;
            return mpv_command(ctx, ptrs);
        }
        finally
        {
            foreach (var h in handles)
                if (h.IsAllocated) h.Free();
        }
    }

    public static string? GetPropertyString(IntPtr ctx, string name)
    {
        var nb = Encoding.UTF8.GetBytes(name + "\0");
        fixed (byte* np = nb)
        {
            var ptr = mpv_get_property_string(ctx, np);
            if (ptr == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUTF8(ptr); }
            finally { mpv_free(ptr); }
        }
    }

    public static double? GetPropertyDouble(IntPtr ctx, string name)
    {
        var nb = Encoding.UTF8.GetBytes(name + "\0");
        double val = 0;
        fixed (byte* np = nb)
            return mpv_get_property(ctx, np, MPV_FORMAT_DOUBLE, &val) == 0 ? val : null;
    }

    public static long? GetPropertyInt64(IntPtr ctx, string name)
    {
        var nb = Encoding.UTF8.GetBytes(name + "\0");
        long val = 0;
        fixed (byte* np = nb)
            return mpv_get_property(ctx, np, MPV_FORMAT_INT64, &val) == 0 ? val : null;
    }

    public static bool? GetPropertyFlag(IntPtr ctx, string name)
    {
        var nb = Encoding.UTF8.GetBytes(name + "\0");
        int flag = 0;
        fixed (byte* np = nb)
            return mpv_get_property(ctx, np, MPV_FORMAT_FLAG, &flag) == 0 ? flag != 0 : null;
    }

    public static object? GetPropertyNode(IntPtr ctx, string name)
    {
        var nb = Encoding.UTF8.GetBytes(name + "\0");
        MpvNode node = default;
        fixed (byte* np = nb)
        {
            if (mpv_get_property(ctx, np, MPV_FORMAT_NODE, &node) != 0) return null;
            try { return ConvertNode(&node); }
            finally { mpv_free_node_contents(&node); }
        }
    }

    static object? ConvertNode(MpvNode* node)
    {
        if (node == null) return null;
        return node->Format switch
        {
            MPV_FORMAT_STRING or MPV_FORMAT_OSD_STRING => Marshal.PtrToStringUTF8(node->U.StringPtr),
            MPV_FORMAT_FLAG => node->U.Flag != 0,
            MPV_FORMAT_INT64 => node->U.Int64,
            MPV_FORMAT_DOUBLE => double.IsFinite(node->U.Double) ? node->U.Double : null,
            MPV_FORMAT_NODE_ARRAY => ConvertArray((MpvNodeList*)node->U.ListPtr),
            MPV_FORMAT_NODE_MAP => ConvertMap((MpvNodeList*)node->U.ListPtr),
            _ => null
        };
    }

    static List<object?> ConvertArray(MpvNodeList* list)
    {
        var arr = new List<object?>(list->Num);
        var vals = (MpvNode*)list->Values;
        for (int i = 0; i < list->Num; i++)
            arr.Add(ConvertNode(&vals[i]));
        return arr;
    }

    static Dictionary<string, object?> ConvertMap(MpvNodeList* list)
    {
        var dict = new Dictionary<string, object?>(list->Num, StringComparer.Ordinal);
        var vals = (MpvNode*)list->Values;
        var keys = (IntPtr*)list->Keys;
        for (int i = 0; i < list->Num; i++)
        {
            var k = Marshal.PtrToStringUTF8(keys[i]) ?? i.ToString();
            dict[k] = ConvertNode(&vals[i]);
        }
        return dict;
    }
}
