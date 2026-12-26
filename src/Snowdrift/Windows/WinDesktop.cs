using System.Runtime.InteropServices;
using Snowdrift.Core;
using static Snowdrift.Windows.Native;

namespace Snowdrift.Windows;

/// <summary>Screens, taskbars and program windows on Windows.</summary>
sealed unsafe class WinDesktop : IDesktop
{
    /// <summary>A window we know, with the border Windows keeps around it but doesn't show.</summary>
    sealed class Known
    {
        public nint Id;
        public RECT Rect;
        public int L, T, R, B;
        public bool MayBeFullScreen, Solid, Decorate, Hides, Bar;
        public Box Box => Box.Edges(Rect.L + L, Rect.T + T, Rect.R - R, Rect.B - B);
    }

    readonly List<Known> _known = [];
    readonly List<nint> _hooks = [];
    readonly WinEventProc _onEvent; // kept alive for Windows
    readonly nint _timer;
    bool _stirred = true, _hotkey;
    long _listAt;

    public event Action? HotkeyPressed;

    public WinDesktop()
    {
        timeBeginPeriod(1);
        _timer = CreateWaitableTimerExW(0, null, 2, 0x1F0003); // precise, without keeping the whole PC's clock fast
        if (_timer != 0) timeEndPeriod(1);
        // Windows tells us when another window comes to the front, is moved, minimized or changes desktop. Everything else is found twice a second.
        _onEvent = (_, _, _, id, _, _, _) => { if (id == 0) _stirred = true; };
        foreach (var (from, to) in new[] { (3u, 3u), (0xAu, 0xBu), (0x16u, 0x17u), (0x8017u, 0x8018u) })
            _hooks.Add(SetWinEventHook(from, to, 0, _onEvent, 0, 0, 0));
    }

    public List<ScreenInfo> Screens()
    {
        var list = new List<ScreenInfo>();
        EnumDisplayMonitors(0, 0, (m, _, _, _) =>
        {
            var i = new MONITORINFOEX { Size = Marshal.SizeOf<MONITORINFOEX>(), Device = "" };
            if (GetMonitorInfoW(m, ref i))
            {
                float scale = GetDpiForMonitor(m, 0, out uint dpi, out _) == 0 && dpi > 0 ? dpi / 96f : 1;
                list.Add(new(i.Device, i.Monitor.Box, scale, (i.Flags & 1) != 0));
            }
            return true;
        }, 0);
        return list;
    }

    public bool Look()
    {
        long now = Environment.TickCount64;
        if (_stirred || now >= _listAt) { _stirred = false; _listAt = now + 500; return List(); }
        // In between, only ask the windows we know where they are.
        bool changed = false;
        foreach (var k in _known)
        {
            if (!GetWindowRect(k.Id, out var r) || !IsWindowVisible(k.Id) || IsIconic(k.Id)) { _listAt = now + 500; return List(); }
            if (r.Box == k.Rect.Box) continue;
            if (r.Box.W != k.Rect.Box.W || r.Box.H != k.Rect.Box.H) _stirred = true; // maximized or resized: look closer next time
            k.Rect = r;
            changed = true;
        }
        return changed;
    }

    /// <summary>Finds every program window you can see, front to back, and the taskbars. True when anything differs from before.</summary>
    bool List()
    {
        var before = _known.ToArray();
        _known.Clear();
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || IsIconic(h)) return true;
            uint ex = (uint)GetWindowLong(h, GWL_EXSTYLE);
            // Click-through windows are overlays (our own snow too), not programs.
            if ((ex & EX_TRANSPARENT) != 0 || !GetWindowRect(h, out var rect) || rect.Box.W < 2 || rect.Box.H < 2 || Cloaked(h)) return true;
            string cls = ClassOf(h);
            if (cls is "Progman" or "WorkerW") return true;
            if (cls is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") { _known.Add(new() { Id = h, Rect = rect, Bar = true }); return true; }
            var box = VisibleBox(h);
            if (box.W < 2 || box.H < 2) return true;
            uint style = (uint)GetWindowLong(h, GWL_STYLE);
            bool helper = (ex & (EX_TOOLWINDOW | EX_NOACTIVATE)) != 0, layered = (ex & EX_LAYERED) != 0;
            _known.Add(new()
            {
                Id = h, Rect = rect, L = box.X - rect.L, T = box.Y - rect.T, R = rect.R - box.Right, B = rect.B - box.Bottom,
                // Maximized programs aren't full screen, also when they draw their own frame and the taskbar is hidden.
                MayBeFullScreen = !helper && !(IsZoomed(h) && (style & (WS_CAPTION | WS_THICKFRAME)) != 0),
                Solid = !helper && !layered, Hides = !layered,
                // Lights and snow go on real program windows: with a title bar or a resize border, and not tiny.
                Decorate = !helper && ((style & WS_CAPTION) == WS_CAPTION || (style & WS_THICKFRAME) != 0) && box.W >= 220 && box.H >= 120,
            });
            return true;
        }, 0);
        if (before.Length != _known.Count) return true;
        for (int i = 0; i < before.Length; i++)
        {
            Known a = before[i], b = _known[i];
            if (a.Id != b.Id || a.Box != b.Box || a.Decorate != b.Decorate || a.Solid != b.Solid || a.MayBeFullScreen != b.MayBeFullScreen) return true;
        }
        return false;
    }

    public View On(ScreenInfo screen)
    {
        var s = screen.Bounds;
        var programs = new List<Box>(); var solid = new List<Box>(); var windows = new List<SceneWindow>();
        Box bar = default;
        bool? full = null;
        foreach (var k in _known)
        {
            var b = k.Box;
            // By its corner: a hidden taskbar slides off its own screen, maybe onto the next.
            if (k.Bar) { if (bar == default && s.Has(b.X, b.Y)) { var c = b.Cut(s); bar = c with { X = c.X - s.X, Y = c.Y - s.Y }; } continue; }
            var cut = b.Cut(s);
            if (cut.Empty) continue;
            var local = b with { X = b.X - s.X, Y = b.Y - s.Y };
            programs.Add(local);
            if (k.Solid) solid.Add(local);
            windows.Add(new(k.Id, local, k.Decorate, k.Hides));
            // The front big window decides whether this screen shows a full-screen game, video or slideshow.
            if (full == null && (long)cut.W * cut.H * 2 >= (long)s.W * s.H) full = k.MayBeFullScreen && b.Covers(s);
        }
        return new(programs, solid, windows, bar, full == true, bar.W > bar.H && bar.Y <= 0 && bar.Bottom > 0 && bar.Bottom < s.H / 4 ? bar.Bottom : 0);
    }

    public (float X, float Y)? Mouse(ScreenInfo s) => GetCursorPos(out var p) ? (p.X - s.Bounds.X, p.Y - s.Bounds.Y) : null;

    /// <summary>The window that holds the desktop icons.</summary>
    public static nint IconHost()
    {
        nint shell = GetShellWindow();
        if (shell == 0 || FindWindowExW(shell, 0, "SHELLDLL_DefView", null) != 0) return shell;
        for (nint h = 0; (h = FindWindowExW(0, h, "WorkerW", null)) != 0;)
            if (FindWindowExW(h, 0, "SHELLDLL_DefView", null) != 0) return h;
        return shell;
    }

    public IGpu OpenGpu(Atlas atlas) => new D3D(atlas);

    public IOverlay Open(ScreenInfo screen, Box place, bool top, IGpu? gpu, Atlas atlas)
    {
        var corner = (screen.Bounds.X, screen.Bounds.Y);
        return gpu is D3D d ? new GpuSnowWindow(place, corner, top, d) : new CpuSnowWindow(place, corner, top, atlas);
    }

    public void Hotkey(bool on)
    {
        if (on == _hotkey) return;
        _hotkey = on;
        if (!on) UnregisterHotKey(0, 1);
        else if (!RegisterHotKey(0, 1, 0x4000 | 2 | 1, 0x78)) Log.Write("Ctrl+Alt+F9 is used by another program."); // F9, no repeat
    }

    void Pump()
    {
        while (PeekMessageW(out var m, 0, 0, 0, 1))
        {
            if (m.Message == 0x312) HotkeyPressed?.Invoke();
            DispatchMessageW(ref m);
        }
    }

    public void Wait(double seconds, bool forFrame)
    {
        // Sleep most of the time, then let Windows wake us at the next screen refresh: one wake-up per frame, whatever the screen's speed.
        double sleep = forFrame ? Math.Max(.001, seconds - .006) : seconds;
        long until = Environment.TickCount64 + (long)(sleep * 1000);
        nint timer = _timer;
        if (timer != 0) { long due = -(long)(sleep * 10_000_000); SetWaitableTimer(timer, &due, 0, 0, 0, false); }
        while (true)
        {
            uint left = timer != 0 ? 1000 : (uint)Math.Max(0, until - Environment.TickCount64);
            uint why = MsgWaitForMultipleObjects(timer != 0 ? 1u : 0u, &timer, false, left, 0x4FF);
            Pump();
            if (timer != 0 ? why == 0 || why == 0x102 : Environment.TickCount64 >= until) break;
        }
        if (!forFrame) return;
        long before = System.Diagnostics.Stopwatch.GetTimestamp(); // the ordinary clock only moves every 15 ms
        // If the screen is off this returns at once or fails, so don't spin.
        if (DwmFlush() != 0) Thread.Sleep(20);
        else if (System.Diagnostics.Stopwatch.GetElapsedTime(before).TotalMilliseconds < .1) Thread.Sleep(3);
    }

    public void Dispose()
    {
        foreach (var h in _hooks) if (h != 0) UnhookWinEvent(h);
        Hotkey(false);
        if (_timer != 0) CloseHandle(_timer); else timeEndPeriod(1);
        GC.KeepAlive(_onEvent);
    }
}
