using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia.Threading;
using Snowdrift.Core;
using static Snowdrift.Mac.ObjC;

namespace Snowdrift.Mac;

/// <summary>Screens and program windows on macOS. Needs no permissions: only the places of windows are read, never what's in them.</summary>
sealed unsafe class MacDesktop : IDesktop
{
    readonly record struct Seen(nint Id, CGRect Rect, int Layer, double Alpha);

    static readonly nint Number_ = Key("kCGWindowNumber"), Layer_ = Key("kCGWindowLayer"), Alpha_ = Key("kCGWindowAlpha"), Bounds_ = Key("kCGWindowBounds");
    readonly Dictionary<string, (CGRect Rect, uint Display)> _places = [];
    readonly Dictionary<uint, CGRect> _free = []; // each screen without menu bar and Dock
    List<Seen> _seen = [], _spare = [];
    long _lookAt, _movedAt;
    bool _wasDown;
    static MacDesktop? _one;
    static nint _handler, _key;

    public event Action? HotkeyPressed;
    public MacDesktop() => _one = this;

    public List<ScreenInfo> Screens()
    {
        var list = new List<ScreenInfo>();
        uint* ids = stackalloc uint[16];
        if (CGGetActiveDisplayList(16, ids, out uint n) != 0) return list;
        _places.Clear();
        for (int i = 0; i < n; i++)
        {
            uint d = ids[i];
            if (CGDisplayMirrorsDisplay(d) != 0) continue;
            var r = CGDisplayBounds(d);
            nint mode = CGDisplayCopyDisplayMode(d);
            double scale = mode == 0 ? 1 : (double)CGDisplayModeGetPixelWidth(mode) / Math.Max(1, CGDisplayModeGetWidth(mode));
            if (mode != 0) CGDisplayModeRelease(mode);
            string id = "display-" + d;
            _places[id] = (r, d);
            list.Add(new(id, new((int)(r.X * scale), (int)(r.Y * scale), (int)Math.Round(r.W * scale), (int)Math.Round(r.H * scale)), (float)scale, d == CGMainDisplayID()));
        }
        Dispatcher.UIThread.Post(ReadFree);
        return list;
    }

    void ReadFree()
    {
        nint pool = objc_autoreleasePoolPush();
        nint all = Class("NSScreen").Call("screens");
        for (nint i = 0, n = all.Call("count"); i < n; i++)
        {
            nint s = all.Call("objectAtIndex:", i);
            uint d = (uint)s.Call("deviceDescription").Call("objectForKey:", Text("NSScreenNumber")).Call("unsignedIntValue");
            var free = RectOf(s, "visibleFrame"); var full = RectOf(s, "frame");
            // Cocoa counts from the bottom; keep the free part as distances from the screen's top left.
            lock (_free) _free[d] = new(free.X - full.X, full.Y + full.H - free.Y - free.H, free.W, free.H);
        }
        objc_autoreleasePoolPop(pool);
    }

    [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")] static extern CGRect RectArm(nint o, nint sel);
    [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend_stret")] static extern void RectIntel(out CGRect r, nint o, nint sel);
    [DllImport("/usr/lib/libobjc.dylib")] static extern nint sel_registerName(string s);
    static CGRect RectOf(nint o, string m)
    {
        if (RuntimeInformation.ProcessArchitecture == Architecture.Arm64) return RectArm(o, sel_registerName(m));
        RectIntel(out var r, o, sel_registerName(m));
        return r;
    }

    public bool Look()
    {
        // Asking for all windows costs about a millisecond, so do it often only while something is being dragged or just moved.
        long now = Environment.TickCount64;
        bool down = CGEventSourceButtonState(0, 0);
        if (down != _wasDown) { _wasDown = down; _lookAt = 0; }
        if (now < _lookAt) return false;
        _lookAt = now + (now - _movedAt < 400 ? 0 : down ? 60 : 350);
        _spare.Clear();
        nint list = CGWindowListCopyWindowInfo(1 | 16, 0);
        if (list == 0) return false;
        for (nint i = 0, n = CFArrayGetCount(list); i < n; i++)
        {
            nint w = CFArrayGetValueAtIndex(list, i);
            int layer = (int)Number(w, Layer_);
            if (layer is not (0 or 24)) continue; // 0: programs, 24: the menu bar
            double alpha = Number(w, Alpha_);
            if (alpha < .05 || !CGRectMakeWithDictionaryRepresentation(CFDictionaryGetValue(w, Bounds_), out var r) || r.W < 2 || r.H < 2) continue;
            _spare.Add(new((nint)Number(w, Number_), r, layer, alpha));
        }
        CFRelease(list);
        bool changed = !_spare.SequenceEqual(_seen);
        (_seen, _spare) = (_spare, _seen);
        if (changed) _movedAt = now;
        return changed;
    }

    public View On(ScreenInfo screen)
    {
        if (!_places.TryGetValue(screen.Id, out var place)) return new([], [], [], default, false);
        var (s, display) = place;
        Box whole = new(0, 0, screen.Bounds.W, screen.Bounds.H);
        int Px(double points) => (int)Math.Round(points * screen.Scale);
        var programs = new List<Box>(); var solid = new List<Box>(); var windows = new List<SceneWindow>();
        bool menu = false; bool? covers = null;
        foreach (var w in _seen)
        {
            var b = Box.Edges(Px(w.Rect.X - s.X), Px(w.Rect.Y - s.Y), Px(w.Rect.X - s.X + w.Rect.W), Px(w.Rect.Y - s.Y + w.Rect.H));
            var cut = b.Cut(whole);
            if (cut.Empty) continue;
            if (w.Layer != 0) { menu |= cut.W > whole.W * .9; continue; }
            programs.Add(b);
            if (w.Alpha > .98) solid.Add(b);
            windows.Add(new(w.Id, b, w.Rect.W >= 220 && w.Rect.H >= 120, w.Alpha > .98));
            if (covers == null && (long)cut.W * cut.H * 2 >= (long)whole.W * whole.H) covers = cut.W >= whole.W && b.Bottom >= whole.H;
        }
        Box dock = default;
        int roof = 0;
        lock (_free)
            if (_free.TryGetValue(display, out var f))
            {
                roof = Px(f.Y);
                int left = Px(f.X), right = Px(f.X + f.W), bottom = Px(f.Y + f.H);
                if (bottom < whole.H - 8) dock = Box.Edges(0, bottom, whole.W, whole.H);
                else if (left > 8) dock = Box.Edges(0, 0, left, whole.H);
                else if (right < whole.W - 8) dock = Box.Edges(right, 0, whole.W, whole.H);
            }
        // A full-screen program has the screen to itself: there's no menu bar.
        return new(programs, solid, windows, dock, covers == true && !menu, menu ? roof : 0);
    }

    public (float X, float Y)? Mouse(ScreenInfo screen)
    {
        if (!_places.TryGetValue(screen.Id, out var p)) return null;
        var m = ObjC.Mouse();
        return ((float)(m.X - p.Rect.X) * screen.Scale, (float)(m.Y - p.Rect.Y) * screen.Scale);
    }

    public IGpu OpenGpu(Atlas atlas) => new Metal(atlas);

    public IOverlay Open(ScreenInfo screen, Box place, bool top, IGpu? gpu, Atlas atlas) =>
        new MacOverlay(_places[screen.Id].Rect, screen.Scale, place, top, gpu as Metal ?? throw new NotSupportedException("Snowdrift needs Metal graphics."));

    public void Hotkey(bool on)
    {
        if (on == (_key != 0)) return;
        Dispatcher.UIThread.Invoke(() =>
        {
            if (!on) { UnregisterEventHotKey(_key); _key = 0; return; }
            var kind = new EventType { Class = 0x6B657962, Kind = 5 }; // 'keyb', pressed
            if (_handler == 0) InstallEventHandler(GetApplicationEventTarget(), &Pressed, 1, &kind, 0, out _handler);
            if (RegisterEventHotKey(101, 0x1000 | 0x800, new() { Signature = 0x534E4F57, Id = 1 }, GetApplicationEventTarget(), 0, out _key) != 0) // Control + Option + F9
            { _key = 0; Log.Write("Control+Option+F9 is used by another program."); }
        });
    }

    [UnmanagedCallersOnly] static int Pressed(nint next, nint e, nint data) { _one?.HotkeyPressed?.Invoke(); return 0; }

    public void Wait(double seconds, bool forFrame) => Thread.Sleep(Math.Max(1, (int)(seconds * 1000)));
    public void Dispose() { } // the main thread may be waiting for us, and the shortcut ends with the program
}

/// <summary>A see-through window the mouse ignores, drawn by Metal.</summary>
sealed class MacOverlay : IOverlay
{
    readonly CGRect _screen;
    readonly float _scale;
    readonly Metal _gpu;
    nint _window, _layer;
    bool _shown;
    public Box Place { get; private set; }
    public bool Alive => _window != 0;

    public MacOverlay(CGRect screen, float scale, Box place, bool top, Metal gpu)
    {
        (_screen, _scale, _gpu, Place) = (screen, scale, gpu, place);
        // Windows may only be touched on the main thread. Drawing may happen here.
        Dispatcher.UIThread.Invoke(() =>
        {
            nint pool = objc_autoreleasePoolPush();
            _window = Class("NSWindow").Call("alloc").Call("initWithContentRect:styleMask:backing:defer:", Frame(), 0, 2, 0);
            _window.Call("setReleasedWhenClosed:", 0);
            _window.Call("setOpaque:", 0);
            _window.Call("setBackgroundColor:", Class("NSColor").Call("clearColor"));
            _window.Call("setHasShadow:", 0);
            _window.Call("setIgnoresMouseEvents:", 1);
            _window.Call("setExcludedFromWindowsMenu:", 1);
            _window.Call("setAnimationBehavior:", 2);
            // On every space, also beside full-screen programs, and never in the window switcher.
            _window.Call("setCollectionBehavior:", 1 | 16 | 64 | 256);
            // In front: above the Dock and the menu bar. Behind: right above the desktop icons.
            _window.Call("setLevel:", top ? 102 : -2147483602);
            _layer = Class("CAMetalLayer").Call("layer").Call("retain");
            _layer.Call("setDevice:", _gpu.Device);
            _layer.Call("setPixelFormat:", 80);
            _layer.Call("setOpaque:", 0);
            _layer.Call("setFramebufferOnly:", 1);
            _layer.Call("setMaximumDrawableCount:", 2);
            _layer.Call("setAllowsNextDrawableTimeout:", 1);
            nint view = _window.Call("contentView");
            view.Call("setLayer:", _layer);
            view.Call("setWantsLayer:", 1);
            _layer.Call("setContentsScale:", (double)_scale);
            _layer.Call("setDrawableSize:", new CGSize(Place.W, Place.H));
            objc_autoreleasePoolPop(pool);
        });
    }

    CGRect Frame()
    {
        double main = CGDisplayBounds(CGMainDisplayID()).H;
        double w = Place.W / _scale, h = Place.H / _scale;
        return new(_screen.X + Place.X / _scale, main - (_screen.Y + Place.Y / _scale) - h, w, h);
    }

    public void Move(Box place)
    {
        Place = place;
        Dispatcher.UIThread.Invoke(() => { _window.Call("setFrame:display:", Frame(), 0); _layer.Call("setDrawableSize:", new CGSize(place.W, place.H)); });
    }

    public void Show(bool on)
    {
        if (on == _shown) return;
        _shown = on;
        nint w = _window;
        Dispatcher.UIThread.Post(() => { if (_window == w && w != 0) w.Call(on ? "orderFrontRegardless" : "orderOut:", 0); });
    }

    public void KeepOrder() { } // the level keeps it in place
    public void HideFromCapture(bool on) { nint w = _window; Dispatcher.UIThread.Post(() => { if (_window == w && w != 0) w.Call("setSharingType:", on ? 0 : 1); }); }

    public void Draw(Batch batch)
    {
        nint pool = objc_autoreleasePoolPush();
        nint drawable = _layer.Call("nextDrawable");
        if (drawable != 0) _gpu.Draw(batch, drawable.Call("texture"), drawable, Place.W, Place.H);
        objc_autoreleasePoolPop(pool);
    }

    public void Dispose()
    {
        nint w = _window, l = _layer;
        _window = _layer = 0;
        if (w == 0) return;
        Dispatcher.UIThread.Post(() => { w.Call("orderOut:", 0); w.Call("close"); w.Call("release"); l.Call("release"); });
    }
}
