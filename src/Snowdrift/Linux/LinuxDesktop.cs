using System.Runtime.InteropServices;
using SkiaSharp;
using Snowdrift.Core;
using static Snowdrift.Linux.X11;

namespace Snowdrift.Linux;

/// <summary>Screens and program windows on Linux: from X11, or from the little GNOME helper on Wayland, where programs can't see each other.</summary>
sealed unsafe class LinuxDesktop : IDesktop
{
    readonly record struct Seen(nint Id, Box Box, bool Full, bool Decorate, bool Solid);

    readonly nint _d, _root;
    readonly int _screen;
    readonly Dictionary<string, nint> _atoms = [];
    readonly HashSet<nint> _watched = [];
    List<Seen> _seen = [];
    bool _stirred = true;
    long _listAt;
    DateTime _helperAt;
    static nint _ours, _otherHandler;

    public event Action? HotkeyPressed { add { } remove { } } // desktops here have their own shortcut settings

    public LinuxDesktop()
    {
        try { XInitThreads(); _d = XOpenDisplay(null); }
        catch (DllNotFoundException e) { throw new NotSupportedException("A system library is missing: " + e.Message); }
        if (_d == 0) throw new NotSupportedException("Snowdrift needs X11 or Xwayland, and this session has neither.");
        _ours = _d;
        // Windows can close while we ask about them. That's no reason to stop, which is what X11 does by default.
        nint before = XSetErrorHandler(&OnError);
        if (before != (nint)(delegate* unmanaged<nint, nint, int>)&OnError) _otherHandler = before;
        _screen = XDefaultScreen(_d);
        _root = XDefaultRootWindow(_d);
        XSelectInput(_d, _root, 1 << 22); // property changes: windows opened, closed or restacked
        Helper.Running(true);
    }

    [UnmanagedCallersOnly]
    static int OnError(nint display, nint error) =>
        display == _ours || _otherHandler == 0 ? 0 : ((delegate* unmanaged<nint, nint, int>)_otherHandler)(display, error);

    nint Atom(string n) => _atoms.TryGetValue(n, out var a) ? a : _atoms[n] = XInternAtom(_d, n, 0);

    nint[] Property(nint w, string name)
    {
        if (XGetWindowProperty(_d, w, Atom(name), 0, 4096, 0, 0, out _, out int format, out nint n, out _, out nint data) != 0 || data == 0) return [];
        var list = format == 32 ? new Span<nint>((void*)data, (int)n).ToArray() : []; // 32-bit values arrive as longs
        XFree(data);
        return list;
    }

    public List<ScreenInfo> Screens()
    {
        var list = new List<ScreenInfo>();
        float scale = float.TryParse(Marshal.PtrToStringUTF8(XGetDefault(_d, "Xft", "dpi")), System.Globalization.CultureInfo.InvariantCulture, out var dpi) && dpi > 40 ? dpi / 96 : 1;
        var m = XRRGetMonitors(_d, _root, 1, out int n);
        for (int i = 0; i < n; i++) list.Add(new("monitor-" + (i + 1), new(m[i].X, m[i].Y, m[i].W, m[i].H), scale, m[i].Primary != 0));
        if (m != null) XRRFreeMonitors(m);
        return list;
    }

    public bool Look()
    {
        while (XPending(_d) > 0)
        {
            XNextEvent(_d, out var e);
            // 28: a property changed. 22, 18, 17: moved, hidden, closed.
            if (e.Type is 22 or 18 or 17 || e.Type == 28 && (e.Atom == Atom("_NET_CLIENT_LIST_STACKING") || e.Atom == Atom("_NET_WM_STATE") || e.Atom == Atom("_NET_CURRENT_DESKTOP"))) _stirred = true;
        }
        long now = Environment.TickCount64;
        if (Helper.Changed(ref _helperAt) is { } text) return Take(FromHelper(text));
        if (_helperAt != default) return false;
        if (!_stirred && now < _listAt) return false;
        _stirred = false; _listAt = now + 1000;
        return Take(FromX11());
    }

    bool Take(List<Seen> now)
    {
        if (now.SequenceEqual(_seen)) return false;
        _seen = now;
        return true;
    }

    List<Seen> FromHelper(string text)
    {
        var list = new List<Seen>();
        double k = 1;
        foreach (var line in text.Split('\n'))
        {
            var p = line.Split(' ');
            // The desktop's own size first: X11 programs may see it larger on scaled screens.
            // (Asked anew each time: XDisplayWidth would keep the size from before a screen was plugged in.)
            if (p is ["size", var w, _] && double.TryParse(w, out double wide) && wide > 0)
            {
                if (XGetGeometry(_d, _root, out _, out _, out _, out uint all, out _, out _, out _) != 0) k = all / wide;
            }
            else if (p.Length == 7 && p[..6].All(x => long.TryParse(x, out _)))
            {
                var v = p[..6].Select(long.Parse).ToArray();
                list.Add(new((nint)v[0], Box.Edges((int)(v[1] * k), (int)(v[2] * k), (int)((v[1] + v[3]) * k), (int)((v[2] + v[4]) * k)), v[5] == 1, p[6] == "1", true));
            }
        }
        return list;
    }

    List<Seen> FromX11()
    {
        var list = new List<Seen>();
        nint desktop = Property(_root, "_NET_CURRENT_DESKTOP").FirstOrDefault(-1);
        var all = Property(_root, "_NET_CLIENT_LIST_STACKING");
        nint hidden = Atom("_NET_WM_STATE_HIDDEN"), full = Atom("_NET_WM_STATE_FULLSCREEN");
        nint[] skip = [Atom("_NET_WM_WINDOW_TYPE_DESKTOP"), Atom("_NET_WM_WINDOW_TYPE_DOCK")];
        nint[] helpers = [Atom("_NET_WM_WINDOW_TYPE_UTILITY"), Atom("_NET_WM_WINDOW_TYPE_TOOLBAR"), Atom("_NET_WM_WINDOW_TYPE_SPLASH"), Atom("_NET_WM_WINDOW_TYPE_NOTIFICATION")];
        _watched.IntersectWith(all);
        for (int i = all.Length - 1; i >= 0; i--) // front to back
        {
            nint w = all[i];
            if (_watched.Add(w)) XSelectInput(_d, w, 1 << 17 | 1 << 22);
            var state = Property(w, "_NET_WM_STATE"); var type = Property(w, "_NET_WM_WINDOW_TYPE");
            if (state.Contains(hidden) || type.Any(skip.Contains)) continue;
            if (Property(w, "_NET_WM_DESKTOP") is [var on, ..] && desktop >= 0 && on != desktop && (uint)on != 0xFFFFFFFF) continue;
            if (XGetGeometry(_d, w, out _, out _, out _, out uint width, out uint height, out _, out _) == 0) continue;
            XTranslateCoordinates(_d, w, _root, 0, 0, out int x, out int y, out _);
            var b = new Box(x, y, (int)width, (int)height);
            if (Property(w, "_GTK_FRAME_EXTENTS") is [var sl, var sr, var st, var sb]) b = Box.Edges(b.X + (int)sl, b.Y + (int)st, b.Right - (int)sr, b.Bottom - (int)sb); // without its shadow
            else if (Property(w, "_NET_FRAME_EXTENTS") is [var l, var r, var t, var bt]) b = Box.Edges(b.X - (int)l, b.Y - (int)t, b.Right + (int)r, b.Bottom + (int)bt); // with its title bar
            list.Add(new(w, b, state.Contains(full), !type.Any(helpers.Contains) && b.W >= 220 && b.H >= 120, true));
        }
        return list;
    }

    public View On(ScreenInfo screen)
    {
        var s = screen.Bounds;
        var programs = new List<Box>(); var windows = new List<SceneWindow>();
        bool? full = null;
        foreach (var w in _seen)
        {
            var cut = w.Box.Cut(s);
            if (cut.Empty) continue;
            var local = w.Box with { X = w.Box.X - s.X, Y = w.Box.Y - s.Y };
            programs.Add(local);
            windows.Add(new(w.Id, local, w.Decorate, w.Solid));
            if (full == null && (long)cut.W * cut.H * 2 >= (long)s.W * s.H) full = w.Full;
        }
        var (bar, roof) = Bars(s);
        return new(programs, programs, windows, bar, full == true, roof);
    }

    /// <summary>The dock and the height of the top bar, from what the desktop leaves free for windows on this screen.</summary>
    (Box Dock, int Roof) Bars(Box s)
    {
        nint desktop = Property(_root, "_NET_CURRENT_DESKTOP").FirstOrDefault(0);
        var free = Property(_root, "_GTK_WORKAREAS_D" + desktop); // GNOME: one for each screen
        if (free.Length < 4) free = Property(_root, "_NET_WORKAREA").Take(4).ToArray();
        for (int i = 0; i + 3 < free.Length; i += 4)
        {
            var f = new Box((int)free[i], (int)free[i + 1], (int)free[i + 2], (int)free[i + 3]);
            if (f.Empty || f.X < s.X || f.Y < s.Y || f.Right > s.Right || f.Bottom > s.Bottom) continue; // another screen's
            int left = f.X - s.X, top = f.Y - s.Y, right = s.Right - f.Right, bottom = s.Bottom - f.Bottom;
            if (Math.Max(left, right) > s.W / 4 || Math.Max(top, bottom) > s.H / 4) continue;
            Box dock = bottom > 0 ? new(0, s.H - bottom, s.W, bottom) : left > 0 ? new(0, top, left, s.H - top)
                : right > 0 ? new(s.W - right, top, right, s.H - top) : top > 0 ? new(0, 0, s.W, top) : default;
            return (dock, top);
        }
        return default;
    }

    // On Wayland, X11 programs only hear about the mouse while it's over an X11 window, so its place would be an old one.
    static readonly bool Wayland = Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") == "wayland" || Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is { Length: > 0 };

    public (float X, float Y)? Mouse(ScreenInfo s) =>
        !Wayland && XQueryPointer(_d, _root, out _, out _, out int x, out int y, out _, out _, out _) != 0 ? (x - s.Bounds.X, y - s.Bounds.Y) : null;

    public IGpu OpenGpu(Atlas atlas) => new Glx(_d, _screen, _root, atlas);
    public IOverlay Open(ScreenInfo screen, Box place, bool top, IGpu? gpu, Atlas atlas) =>
        // Without a compositor a see-through window is a black one, over everything.
        !Wayland && XGetSelectionOwner(_d, Atom("_NET_WM_CM_S" + _screen)) == 0 ? throw new NotSupportedException("This desktop can't show see-through windows. Turn on its window effects (a compositor such as picom).") :
        new LinuxOverlay(_d, _root, screen, place, top, gpu as Glx ?? throw new NotSupportedException("Snowdrift needs OpenGL."), Atom);
    public void Hotkey(bool on) { }
    public void Wait(double seconds, bool forFrame) => Thread.Sleep(Math.Max(1, (int)(seconds * 1000)));
    public void Dispose() { Helper.Running(false); _ours = 0; XCloseDisplay(_d); }
}

/// <summary>OpenGL for see-through windows.</summary>
sealed unsafe class Glx : IGpu
{
    readonly nint _d, _root, _context, _hidden, _map;
    readonly Gl _gl;
    readonly delegate* unmanaged<nint, nint, int, void> _interval;
    public readonly VisualInfo Visual;
    public string Name => "OpenGL on " + _gl.Card;

    public Glx(nint d, int screen, nint root, Atlas atlas)
    {
        (_d, _root) = (d, root);
        // RGBA with 8 bits each, two buffers, for windows. Then the one whose window can be see-through (depth 32).
        int[] wanted = [0x8010, 1, 0x8011, 1, 8, 8, 9, 8, 10, 8, 11, 8, 5, 1, 0];
        nint* all = glXChooseFBConfig(d, screen, wanted, out int n);
        nint config = 0;
        for (int i = 0; i < n && config == 0; i++)
        {
            var v = glXGetVisualFromFBConfig(d, all[i]);
            if (v == null) continue;
            if (v->Depth == 32) { config = all[i]; Visual = *v; }
            XFree((nint)v);
        }
        if (all != null) XFree((nint)all);
        if (config == 0) throw new NotSupportedException("OpenGL can't draw see-through windows here.");
        _context = glXCreateNewContext(d, config, 0x8014, 0, 1);
        if (_context == 0) throw new NotSupportedException("OpenGL can't start here.");
        // A tiny window that's never shown, so drawing can start before there's a real one.
        _map = XCreateColormap(d, root, Visual.Visual, 0);
        var a = new Attributes { Colormap = _map, OverrideRedirect = 1 };
        _hidden = XCreateWindow(d, root, -10, -10, 1, 1, 0, 32, 1, Visual.Visual, 1 << 3 | 1 << 9 | 1 << 13, ref a);
        if (glXMakeCurrent(d, _hidden, _context) == 0) throw new NotSupportedException("OpenGL can't be used here.");
        _gl = new(atlas, glXGetProcAddressARB);
        _interval = (delegate* unmanaged<nint, nint, int, void>)glXGetProcAddressARB("glXSwapIntervalEXT");
    }

    public void NoWaiting(nint window) { if (glXMakeCurrent(_d, window, _context) != 0 && _interval != null) _interval(_d, window, 0); }

    public void Draw(Batch batch, nint window, int width, int height)
    {
        if (glXMakeCurrent(_d, window, _context) == 0) throw new InvalidOperationException("OpenGL lost the window.");
        _gl.Draw(batch, width, height);
        glXSwapBuffers(_d, window);
    }

    public SKBitmap Shot(Batch batch, int width, int height)
    {
        // Its own window, made at the right size like the ones for snow: a resized one keeps its old size until something is shown in it.
        var a = new Attributes { Colormap = _map, OverrideRedirect = 1 };
        nint w = XCreateWindow(_d, _root, 0, 0, (uint)width, (uint)height, 0, 32, 1, Visual.Visual, 1 << 1 | 1 << 3 | 1 << 9 | 1 << 13, ref a);
        try
        {
            XMapWindow(_d, w);
            XSync(_d, 0);
            NoWaiting(w);
            _gl.Draw(batch, width, height);
            return _gl.Read(width, height);
        }
        finally { Leave(); XDestroyWindow(_d, w); }
    }

    public void Leave() => glXMakeCurrent(_d, _hidden, _context);

    public void Dispose()
    {
        Leave();
        _gl.Dispose();
        glXMakeCurrent(_d, 0, 0);
        glXDestroyContext(_d, _context);
        XDestroyWindow(_d, _hidden); XFreeColormap(_d, _map);
    }
}

/// <summary>A see-through window the mouse ignores.</summary>
sealed unsafe class LinuxOverlay : IOverlay
{
    readonly nint _d, _map;
    readonly ScreenInfo _screen;
    readonly Glx _gpu;
    nint _w;
    bool _shown;
    public Box Place { get; private set; }
    public bool Alive => _w != 0;

    public LinuxOverlay(nint d, nint root, ScreenInfo screen, Box place, bool top, Glx gpu, Func<string, nint> atom)
    {
        (_d, _screen, _gpu, Place) = (d, screen, gpu, place);
        _map = XCreateColormap(d, root, gpu.Visual.Visual, 0);
        var a = new Attributes { Colormap = _map, OverrideRedirect = top ? 1 : 0 };
        _w = XCreateWindow(d, root, screen.Bounds.X + place.X, screen.Bounds.Y + place.Y, (uint)place.W, (uint)Tall, 0, 32, 1, gpu.Visual.Visual, 1 << 1 | 1 << 3 | 1 << 9 | 1 << 13, ref a);
        XStoreName(d, _w, "Snowdrift snow");
        void Set(string name, params nint[] v) { fixed (nint* p = v) XChangeProperty(d, _w, atom(name), 4, 32, 0, p, v.Length); }
        if (!top)
        {
            Set("_NET_WM_WINDOW_TYPE", atom("_NET_WM_WINDOW_TYPE_DESKTOP")); // stays behind every program
            Set("_NET_WM_STATE", atom("_NET_WM_STATE_BELOW"), atom("_NET_WM_STATE_STICKY"), atom("_NET_WM_STATE_SKIP_TASKBAR"), atom("_NET_WM_STATE_SKIP_PAGER"));
        }
        // An empty shape for clicks: they all go to whatever is behind.
        nint none = XFixesCreateRegion(d, 0, 0);
        XFixesSetWindowShapeRegion(d, _w, 2, 0, 0, none);
        XFixesDestroyRegion(d, none);
        gpu.NoWaiting(_w);
    }

    // One pixel short of the whole screen, or GNOME takes it for a full-screen game and hides its top bar.
    int Tall => Place.H >= _screen.Bounds.H ? Place.H - 1 : Place.H;

    public void Move(Box place) { Place = place; XMoveResizeWindow(_d, _w, _screen.Bounds.X + place.X, _screen.Bounds.Y + place.Y, (uint)place.W, (uint)Tall); }
    public void Show(bool on)
    {
        if (on == _shown) return;
        _shown = on;
        if (on) XMapWindow(_d, _w); else XUnmapWindow(_d, _w);
        XFlush(_d);
    }
    public void KeepOrder() { }
    public void HideFromCapture(bool on) { }
    public void Draw(Batch batch) => _gpu.Draw(batch, _w, Place.W, Tall);
    public void Dispose()
    {
        if (_w == 0) return;
        _gpu.Leave();
        XDestroyWindow(_d, _w); XFreeColormap(_d, _map); XFlush(_d);
        _w = 0;
    }
}

/// <summary>
/// The GNOME helper: a tiny shell extension that writes where windows are to a private file in memory, and only while Snowdrift runs.
/// It's needed on Wayland, where programs aren't told about each other's windows.
/// </summary>
static class Helper
{
    const string Id = "snowdrift@snowdrift.app";
    static string RunDir => Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") ?? "/tmp";
    static string File_ => Path.Combine(RunDir, "snowdrift-windows");
    static string Flag => Path.Combine(RunDir, "snowdrift-on");
    static long _nextCheck;

    public static bool Useful => OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") == "wayland"
        && (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").Contains("GNOME");
    public static bool Working => File.Exists(File_);

    public static void Running(bool on)
    {
        try { if (on) File.WriteAllText(Flag, ""); else { File.Delete(Flag); File.Delete(File_); } }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write("Helper: " + e.Message); }
    }

    /// <summary>The new list, when there is one. <paramref name="at"/> stays empty while there's no helper.</summary>
    public static string? Changed(ref DateTime at)
    {
        long now = Environment.TickCount64;
        if (at == default && now < _nextCheck) return null;
        _nextCheck = now + 1000;
        try
        {
            var t = File.GetLastWriteTimeUtc(File_);
            if (t.Year < 2000) { at = default; return null; }
            if (t == at) return null;
            string text = File.ReadAllText(File_);
            at = t;
            return text;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Puts the helper in the user's own extensions and switches it on. GNOME loads it at the next sign-in.</summary>
    public static async Task<bool> Install()
    {
        try
        {
            string to = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "gnome-shell", "extensions", Id);
            Directory.CreateDirectory(to);
            foreach (var name in new[] { "metadata.json", "extension.js" })
            {
                using var from = Avalonia.Platform.AssetLoader.Open(new Uri("avares://Snowdrift/Linux/gnome/" + name));
                using var file = File.Create(Path.Combine(to, name));
                from.CopyTo(file);
            }
            // The switch for extensions that aren't loaded yet is GNOME's own list of them.
            string now = (await Run("gsettings", "get", "org.gnome.shell", "enabled-extensions")).Trim();
            if (!now.Contains(Id))
                await Run("gsettings", "set", "org.gnome.shell", "enabled-extensions", now.EndsWith(']') && now.Contains('\'') ? now[..^1] + $", '{Id}']" : $"['{Id}']");
            return true;
        }
        catch (Exception e) { Log.Write("Helper: " + e.Message); return false; }
    }

    static async Task<string> Run(string program, params string[] args)
    {
        using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(program, args) { RedirectStandardOutput = true })!;
        string text = await p.StandardOutput.ReadToEndAsync();
        await p.WaitForExitAsync();
        return p.ExitCode == 0 ? text : throw new InvalidOperationException($"{program} ended with {p.ExitCode}");
    }
}
