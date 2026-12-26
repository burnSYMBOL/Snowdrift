using System.Runtime.InteropServices;

namespace Snowdrift.Linux;

/// <summary>The X11 and GLX calls the snow needs. On Wayland they reach the screen through Xwayland, which Ubuntu always has.</summary>
static unsafe class X11
{
    const string X = "libX11.so.6", Fixes = "libXfixes.so.3", RandR = "libXrandr.so.2", GL = "libGL.so.1";

    [StructLayout(LayoutKind.Sequential)] public struct Attributes
    {
        public nint BackPixmap, BackPixel, BorderPixmap, BorderPixel; public int BitGravity, WinGravity, BackingStore; public nint BackingPlanes, BackingPixel;
        public int SaveUnder; public nint EventMask, DoNotPropagate; public int OverrideRedirect; public nint Colormap, Cursor;
    }
    [StructLayout(LayoutKind.Sequential)] public struct VisualInfo { public nint Visual, Id; public int Screen, Depth, Class; public nint Red, Green, Blue; public int Size, Bits; }
    [StructLayout(LayoutKind.Sequential)] public struct Monitor { public nint Name; public int Primary, Automatic, Outputs, X, Y, W, H, Mw, Mh; public nint List; }
    [StructLayout(LayoutKind.Explicit, Size = 192)] public struct Event { [FieldOffset(0)] public int Type; [FieldOffset(32)] public nint Window; [FieldOffset(40)] public nint Atom; }

    [DllImport(X)] public static extern int XInitThreads();
    [DllImport(X)] public static extern nint XOpenDisplay(string? name);
    [DllImport(X)] public static extern int XCloseDisplay(nint d);
    [DllImport(X)] public static extern nint XSetErrorHandler(delegate* unmanaged<nint, nint, int> f);
    [DllImport(X)] public static extern nint XDefaultRootWindow(nint d);
    [DllImport(X)] public static extern int XDefaultScreen(nint d);
    [DllImport(X)] public static extern int XDisplayWidth(nint d, int s);
    [DllImport(X)] public static extern nint XInternAtom(nint d, string name, int onlyIfExists);
    [DllImport(X)] public static extern int XGetWindowProperty(nint d, nint w, nint atom, nint offset, nint length, int delete, nint type, out nint realType, out int format, out nint count, out nint left, out nint data);
    [DllImport(X)] public static extern int XChangeProperty(nint d, nint w, nint atom, nint type, int format, int mode, nint* data, int n);
    [DllImport(X)] public static extern nint XGetSelectionOwner(nint d, nint selection);
    [DllImport(X)] public static extern int XFree(nint p);
    [DllImport(X)] public static extern int XGetGeometry(nint d, nint w, out nint root, out int x, out int y, out uint width, out uint height, out uint border, out uint depth);
    [DllImport(X)] public static extern int XTranslateCoordinates(nint d, nint from, nint to, int x, int y, out int rx, out int ry, out nint child);
    [DllImport(X)] public static extern int XQueryPointer(nint d, nint w, out nint root, out nint child, out int rx, out int ry, out int wx, out int wy, out uint mask);
    [DllImport(X)] public static extern int XSelectInput(nint d, nint w, nint mask);
    [DllImport(X)] public static extern int XPending(nint d);
    [DllImport(X)] public static extern int XNextEvent(nint d, out Event e);
    [DllImport(X)] public static extern nint XCreateColormap(nint d, nint w, nint visual, int alloc);
    [DllImport(X)] public static extern int XFreeColormap(nint d, nint map);
    [DllImport(X)] public static extern nint XCreateWindow(nint d, nint parent, int x, int y, uint w, uint h, uint border, int depth, uint cls, nint visual, nint mask, ref Attributes a);
    [DllImport(X)] public static extern int XDestroyWindow(nint d, nint w);
    [DllImport(X)] public static extern int XMapWindow(nint d, nint w);
    [DllImport(X)] public static extern int XUnmapWindow(nint d, nint w);
    [DllImport(X)] public static extern int XMoveResizeWindow(nint d, nint w, int x, int y, uint width, uint height);
    [DllImport(X)] public static extern int XStoreName(nint d, nint w, string name);
    [DllImport(X)] public static extern int XFlush(nint d);
    [DllImport(X)] public static extern int XSync(nint d, int discard);
    [DllImport(X)] public static extern nint XGetDefault(nint d, string program, string option);
    [DllImport(Fixes)] public static extern nint XFixesCreateRegion(nint d, nint rects, int n);
    [DllImport(Fixes)] public static extern void XFixesDestroyRegion(nint d, nint region);
    [DllImport(Fixes)] public static extern void XFixesSetWindowShapeRegion(nint d, nint w, int kind, int dx, int dy, nint region);
    [DllImport(RandR)] public static extern Monitor* XRRGetMonitors(nint d, nint w, int active, out int n);
    [DllImport(RandR)] public static extern void XRRFreeMonitors(Monitor* m);

    [DllImport(GL)] public static extern nint* glXChooseFBConfig(nint d, int screen, int[] wanted, out int n);
    [DllImport(GL)] public static extern VisualInfo* glXGetVisualFromFBConfig(nint d, nint config);
    [DllImport(GL)] public static extern nint glXCreateNewContext(nint d, nint config, int type, nint share, int direct);
    [DllImport(GL)] public static extern int glXMakeCurrent(nint d, nint drawable, nint context);
    [DllImport(GL)] public static extern void glXSwapBuffers(nint d, nint drawable);
    [DllImport(GL)] public static extern void glXDestroyContext(nint d, nint context);
    [DllImport(GL)] public static extern nint glXGetProcAddressARB(string name);
}
