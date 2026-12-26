using System.ComponentModel;
using System.Runtime.InteropServices;
using SkiaSharp;
using Snowdrift.Core;
using static Snowdrift.Windows.Native;

namespace Snowdrift.Windows;

/// <summary>One see-through window that the mouse ignores completely.</summary>
abstract class SnowWindow : IOverlay
{
    const string ClassName = "SnowdriftSnow";
    static readonly WndProc Proc = OnMessage; // kept alive for Windows
    static bool _registered;

    public nint Handle { get; private set; }
    /// <summary>In pixels from the corner of its screen.</summary>
    public Box Place { get; private set; }
    readonly int _x, _y;
    protected (int X, int Y) At => (_x + Place.X, _y + Place.Y);
    public bool Top { get; }
    /// <summary>The desktop window this one sits on (wallpaper snow only).</summary>
    public nint Host { get; }
    bool _shown;

    protected SnowWindow(Box place, (int X, int Y) corner, bool top, bool gpu)
    {
        if (!_registered)
        {
            var c = new WNDCLASSEX
            {
                Size = Marshal.SizeOf<WNDCLASSEX>(), WndProc = Marshal.GetFunctionPointerForDelegate(Proc),
                Instance = GetModuleHandleW(null), ClassName = ClassName,
            };
            if (RegisterClassExW(ref c) == 0) throw new Win32Exception();
            _registered = true;
        }
        Top = top;
        Place = place;
        (_x, _y) = corner;
        // Owned by the desktop, wallpaper snow stays right above it, also after Win+D (show desktop).
        Host = top ? 0 : WinDesktop.IconHost();
        uint ex = EX_LAYERED | EX_TRANSPARENT | EX_TOOLWINDOW | EX_NOACTIVATE | (top ? EX_TOPMOST : 0) | (gpu ? EX_NOREDIRECTIONBITMAP : 0);
        Handle = CreateWindowExW(ex, ClassName, "Snowdrift snow", WS_POPUP, At.X, At.Y, place.W, place.H, Host, 0, GetModuleHandleW(null), 0);
        if (Handle == 0) throw new Win32Exception();
        // Tells Explorer this isn't a full-screen app, so the taskbar stays where it is.
        SetPropW(Handle, "NonRudeHWND", 1);
        if (gpu) SetLayeredWindowAttributes(Handle, 0, 255, 2);
    }

    static nint OnMessage(nint h, uint msg, nint w, nint l) => msg switch
    {
        0x84 => -1,  // WM_NCHITTEST: nothing here to click
        0x21 => 3,   // WM_MOUSEACTIVATE: never take the focus
        0x02E0 => 0, // WM_DPICHANGED: we size ourselves
        0x10 => 0,   // WM_CLOSE
        _ => DefWindowProcW(h, msg, w, l),
    };

    public bool Alive => IsWindow(Handle) && (Top || Host == WinDesktop.IconHost());

    public void Move(Box b)
    {
        bool size = b.W != Place.W || b.H != Place.H;
        Place = b;
        SetWindowPos(Handle, 0, At.X, At.Y, b.W, b.H, SWP_NOACTIVATE | SWP_NOZORDER | SWP_NOOWNERZORDER);
        if (size) Resized();
    }

    public void Show(bool on)
    {
        if (on == _shown) return;
        _shown = on;
        ShowWindow(Handle, on ? 8 : 0); // 8 = show without activating
        if (on) KeepOrder();
    }

    public void HideFromCapture(bool on) => SetWindowDisplayAffinity(Handle, on ? 0x11u : 0);

    /// <summary>Back to the front (the taskbar puts itself on top when clicked) or right above the desktop.</summary>
    public void KeepOrder()
    {
        if (!_shown) return;
        const uint stay = SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_NOSENDCHANGING;
        if (Top) { SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, stay); return; }
        if (Host == 0) { SetWindowPos(Handle, HWND_BOTTOM, 0, 0, 0, 0, stay); return; }
        // Look at what lies right above the desktop. That should be this window, or the snow of another screen.
        nint above = GetWindow(Host, 3);
        while (above != 0 && above != Handle && ClassOf(above) == ClassName) above = GetWindow(above, 3);
        if (above == Handle) return;
        // Going behind a topmost window (the taskbar) could make the snow topmost too.
        if (above != 0 && ((uint)GetWindowLong(above, GWL_EXSTYLE) & EX_TOPMOST) != 0) above = HWND_NOTOPMOST;
        SetWindowPos(Handle, above, 0, 0, 0, 0, stay);
    }

    public abstract void Draw(Batch batch);
    protected abstract void Resized();
    public virtual void Dispose() { if (Handle != 0) DestroyWindow(Handle); Handle = 0; }
}

/// <summary>Draws with the processor. Slower, but works on every PC.</summary>
sealed unsafe class CpuSnowWindow : SnowWindow
{
    readonly SkiaPainter _painter;
    nint _dc, _bitmap, _old;
    SKSurface? _surface;

    public CpuSnowWindow(Box place, (int, int) corner, bool top, Atlas atlas) : base(place, corner, top, gpu: false)
    {
        _painter = new(atlas);
        Resized();
    }

    protected override void Resized()
    {
        Free();
        _dc = CreateCompatibleDC(0);
        var bi = new BITMAPINFOHEADER { Size = sizeof(BITMAPINFOHEADER), Width = Place.W, Height = -Place.H, Planes = 1, BitCount = 32 };
        _bitmap = CreateDIBSection(_dc, &bi, 0, out nint bits, 0, 0);
        if (_bitmap == 0) throw new Win32Exception();
        _old = SelectObject(_dc, _bitmap);
        _surface = SKSurface.Create(new SKImageInfo(Place.W, Place.H, SKColorType.Bgra8888, SKAlphaType.Premul), bits, Place.W * 4)
            ?? throw new InvalidOperationException("No drawing surface.");
    }

    public override void Draw(Batch batch)
    {
        _surface!.Canvas.Clear(SKColors.Transparent);
        _painter.Paint(_surface.Canvas, batch);
        _surface.Flush();
        var pos = new POINT { X = At.X, Y = At.Y };
        var size = new SIZE { W = Place.W, H = Place.H };
        var from = new POINT();
        var blend = new BLENDFUNCTION { Alpha = 255, Format = 1 };
        if (!UpdateLayeredWindow(Handle, 0, &pos, &size, _dc, &from, 0, &blend, 2)) throw new Win32Exception();
    }

    void Free()
    {
        _surface?.Dispose(); _surface = null;
        if (_dc != 0) { SelectObject(_dc, _old); DeleteObject(_bitmap); DeleteDC(_dc); }
        _dc = _bitmap = 0;
    }

    public override void Dispose() { Free(); _painter?.Dispose(); base.Dispose(); }
}
