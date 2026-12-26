using System.Runtime.InteropServices;
using Snowdrift.Core;

namespace Snowdrift.Windows;

/// <summary>The Windows calls the snow windows need.</summary>
static unsafe class Native
{
    public delegate nint WndProc(nint hwnd, uint msg, nint w, nint l);
    public delegate void WinEventProc(nint hook, uint what, nint hwnd, int id, int child, uint thread, uint time);
    public delegate bool EnumWindowsProc(nint hwnd, nint l);
    public delegate bool MonitorProc(nint monitor, nint dc, nint rect, nint l);

    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; public readonly Box Box => Box.Edges(L, T, R, B); }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; }
    [StructLayout(LayoutKind.Sequential)] public struct MSG { public nint Hwnd; public uint Message; public nint W, L; public uint Time; public POINT Pt; public uint Private; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WNDCLASSEX
    {
        public int Size; public uint Style; public nint WndProc; public int ClsExtra, WndExtra; public nint Instance, Icon, Cursor, Background;
        [MarshalAs(UnmanagedType.LPWStr)] public string? Menu; [MarshalAs(UnmanagedType.LPWStr)] public string ClassName; public nint IconSm;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MONITORINFOEX { public int Size; public RECT Monitor, Work; public uint Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device; }
    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFOHEADER { public int Size, Width, Height; public short Planes, BitCount; public int Compression, SizeImage, XPels, YPels, ClrUsed, ClrImportant; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLENDFUNCTION { public byte Op, Flags, Alpha, Format; }

    public const uint WS_POPUP = 0x80000000, WS_CAPTION = 0x00C00000, WS_THICKFRAME = 0x00040000;
    public const uint EX_TOPMOST = 8, EX_TRANSPARENT = 0x20, EX_TOOLWINDOW = 0x80, EX_LAYERED = 0x80000, EX_NOREDIRECTIONBITMAP = 0x200000, EX_NOACTIVATE = 0x08000000;
    public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10, SWP_NOOWNERZORDER = 0x200, SWP_NOSENDCHANGING = 0x400;
    public static readonly nint HWND_TOPMOST = -1, HWND_BOTTOM = 1, HWND_NOTOPMOST = -2;
    public const int GWL_STYLE = -16, GWL_EXSTYLE = -20;

    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern ushort RegisterClassExW(ref WNDCLASSEX c);
    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern nint CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint param);
    [DllImport("user32")] public static extern nint DefWindowProcW(nint h, uint m, nint w, nint l);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool SetPropW(nint h, string name, nint value);
    [DllImport("user32")] public static extern bool AllowSetForegroundWindow(int process);
    [DllImport("user32")] public static extern bool DestroyWindow(nint h);
    [DllImport("user32")] public static extern bool ShowWindow(nint h, int cmd);
    [DllImport("user32")] public static extern bool IsWindow(nint h);
    [DllImport("user32")] public static extern bool IsWindowVisible(nint h);
    [DllImport("user32")] public static extern bool IsIconic(nint h);
    [DllImport("user32")] public static extern bool IsZoomed(nint h);
    [DllImport("user32")] public static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32")] public static extern bool SetLayeredWindowAttributes(nint h, uint key, byte alpha, uint flags);
    [DllImport("user32", SetLastError = true)]
    public static extern bool UpdateLayeredWindow(nint h, nint dst, POINT* pos, SIZE* size, nint src, POINT* srcPos, uint key, BLENDFUNCTION* blend, uint flags);
    [DllImport("user32")] public static extern bool SetWindowDisplayAffinity(nint h, uint affinity);
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] public static extern nint GetWindowLong(nint h, int i);
    [DllImport("user32")] public static extern bool GetWindowRect(nint h, out RECT r);
    [DllImport("user32")] public static extern nint GetWindow(nint h, uint cmd);
    [DllImport("user32")] public static extern nint GetShellWindow();
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern nint FindWindowExW(nint parent, nint after, string? cls, string? name);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassNameW(nint h, char* s, int n);
    [DllImport("user32")] public static extern bool EnumWindows(EnumWindowsProc p, nint l);
    [DllImport("user32")] public static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorProc p, nint l);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfoW(nint m, ref MONITORINFOEX i);
    [DllImport("shcore")] public static extern int GetDpiForMonitor(nint m, int type, out uint x, out uint y);
    [DllImport("user32")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32")] public static extern bool PeekMessageW(out MSG m, nint h, uint min, uint max, uint remove);
    [DllImport("user32")] public static extern nint DispatchMessageW(ref MSG m);
    [DllImport("user32")] public static extern uint MsgWaitForMultipleObjects(uint n, nint* handles, bool all, uint ms, uint mask);
    [DllImport("user32")] public static extern nint SetWinEventHook(uint from, uint to, nint module, WinEventProc proc, uint process, uint thread, uint flags);
    [DllImport("user32")] public static extern bool UnhookWinEvent(nint hook);
    [DllImport("kernel32")] public static extern nint CreateWaitableTimerExW(nint security, [MarshalAs(UnmanagedType.LPWStr)] string? name, uint flags, uint access);
    [DllImport("kernel32")] public static extern bool SetWaitableTimer(nint timer, long* due, int period, nint done, nint arg, bool resume);
    [DllImport("kernel32")] public static extern bool CloseHandle(nint h);
    [DllImport("user32", SetLastError = true)] public static extern bool RegisterHotKey(nint h, int id, uint mods, uint vk);
    [DllImport("user32")] public static extern bool UnregisterHotKey(nint h, int id);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern nint GetModuleHandleW(string? name);
    [DllImport("dwmapi")] public static extern int DwmFlush();
    [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(nint h, int attr, void* v, int size);
    [DllImport("gdi32")] public static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32")] public static extern bool DeleteDC(nint dc);
    [DllImport("gdi32")] public static extern nint SelectObject(nint dc, nint o);
    [DllImport("gdi32")] public static extern bool DeleteObject(nint o);
    [DllImport("gdi32", SetLastError = true)] public static extern nint CreateDIBSection(nint dc, BITMAPINFOHEADER* bi, uint usage, out nint bits, nint section, uint offset);
    [DllImport("winmm")] public static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm")] public static extern uint timeEndPeriod(uint ms);

    public static string ClassOf(nint h)
    {
        char* s = stackalloc char[128];
        int n = GetClassNameW(h, s, 128);
        return new string(s, 0, Math.Max(0, n));
    }

    public static bool Cloaked(nint h)
    {
        int v = 0;
        return DwmGetWindowAttribute(h, 14, &v, 4) == 0 && v != 0;
    }

    /// <summary>The window as you see it, without Windows' invisible resize border.</summary>
    public static Box VisibleBox(nint h)
    {
        RECT r;
        if (DwmGetWindowAttribute(h, 9, &r, sizeof(RECT)) != 0 && !GetWindowRect(h, out r)) return default;
        return r.Box;
    }
}
