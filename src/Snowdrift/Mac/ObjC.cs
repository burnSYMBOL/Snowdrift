using System.Runtime.InteropServices;

namespace Snowdrift.Mac;

[StructLayout(LayoutKind.Sequential)] record struct CGPoint(double X, double Y);
[StructLayout(LayoutKind.Sequential)] record struct CGSize(double W, double H);
[StructLayout(LayoutKind.Sequential)] record struct CGRect(double X, double Y, double W, double H);
[StructLayout(LayoutKind.Sequential)] record struct MTLRegion(nint X, nint Y, nint Z, nint W, nint H, nint D);
[StructLayout(LayoutKind.Sequential)] record struct MTLScissor(nint X, nint Y, nint W, nint H);
[StructLayout(LayoutKind.Sequential)] record struct MTLClear(double R, double G, double B, double A);

/// <summary>The few macOS calls the snow needs, without any extra library.</summary>
static unsafe class ObjC
{
    const string Lib = "/usr/lib/libobjc.dylib", CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation", CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics",
        MTL = "/System/Library/Frameworks/Metal.framework/Metal", Carbon = "/System/Library/Frameworks/Carbon.framework/Carbon";

    [DllImport(Lib)] static extern nint objc_getClass(string name);
    [DllImport(Lib)] static extern nint sel_registerName(string name);
    [DllImport(Lib)] public static extern nint objc_autoreleasePoolPush();
    [DllImport(Lib)] public static extern void objc_autoreleasePoolPop(nint pool);
    const string Send = "objc_msgSend";
    [DllImport(Lib, EntryPoint = Send)] static extern nint S(nint o, nint sel);
    [DllImport(Lib, EntryPoint = Send)] static extern nint S(nint o, nint sel, nint a);
    [DllImport(Lib, EntryPoint = Send)] static extern nint S(nint o, nint sel, nint a, nint b);
    [DllImport(Lib, EntryPoint = Send)] static extern nint S(nint o, nint sel, nint a, nint b, nint c);
    [DllImport(Lib, EntryPoint = Send)] static extern nint S(nint o, nint sel, nint a, nint b, nint c, nint d);
    [DllImport(Lib, EntryPoint = Send)] static extern nint S(nint o, nint sel, nint a, nint b, nint c, nint d, nint e);
    [DllImport(Lib, EntryPoint = Send)] static extern void SD(nint o, nint sel, double a);
    [DllImport(Lib, EntryPoint = Send)] static extern void SSize(nint o, nint sel, CGSize a);
    [DllImport(Lib, EntryPoint = Send)] static extern nint SRect(nint o, nint sel, CGRect a);
    [DllImport(Lib, EntryPoint = Send)] static extern nint SRect(nint o, nint sel, CGRect a, nint b);
    [DllImport(Lib, EntryPoint = Send)] static extern nint SRect(nint o, nint sel, CGRect a, nint b, nint c, nint d);
    [DllImport(Lib, EntryPoint = Send)] static extern void SClear(nint o, nint sel, MTLClear a);
    [DllImport(Lib, EntryPoint = Send)] static extern void SScissor(nint o, nint sel, MTLScissor a);
    [DllImport(Lib, EntryPoint = Send)] static extern void SRegion(nint o, nint sel, MTLRegion a, nint level, nint bytes, nint row);
    [DllImport(Lib, EntryPoint = Send)] static extern void SGet(nint o, nint sel, nint bytes, nint row, MTLRegion a, nint level);

    static readonly Dictionary<string, nint> Names = [];
    static nint Sel(string n) { lock (Names) return Names.TryGetValue(n, out var s) ? s : Names[n] = sel_registerName(n); }

    public static nint Class(string n) => objc_getClass(n);
    public static nint Call(this nint o, string m) => S(o, Sel(m));
    public static nint Call(this nint o, string m, nint a) => S(o, Sel(m), a);
    public static nint Call(this nint o, string m, nint a, nint b) => S(o, Sel(m), a, b);
    public static nint Call(this nint o, string m, nint a, nint b, nint c) => S(o, Sel(m), a, b, c);
    public static nint Call(this nint o, string m, nint a, nint b, nint c, nint d) => S(o, Sel(m), a, b, c, d);
    public static nint Call(this nint o, string m, nint a, nint b, nint c, nint d, nint e) => S(o, Sel(m), a, b, c, d, e);
    public static void Call(this nint o, string m, double a) => SD(o, Sel(m), a);
    public static void Call(this nint o, string m, CGSize a) => SSize(o, Sel(m), a);
    public static nint Call(this nint o, string m, CGRect a) => SRect(o, Sel(m), a);
    public static nint Call(this nint o, string m, CGRect a, nint b) => SRect(o, Sel(m), a, b);
    public static nint Call(this nint o, string m, CGRect a, nint b, nint c, nint d) => SRect(o, Sel(m), a, b, c, d);
    public static void Call(this nint o, string m, MTLClear a) => SClear(o, Sel(m), a);
    public static void Call(this nint o, string m, MTLScissor a) => SScissor(o, Sel(m), a);
    public static void Replace(this nint texture, MTLRegion r, nint bytes, nint row) => SRegion(texture, Sel("replaceRegion:mipmapLevel:withBytes:bytesPerRow:"), r, 0, bytes, row);
    public static void Read(this nint texture, nint bytes, nint row, MTLRegion r) => SGet(texture, Sel("getBytes:bytesPerRow:fromRegion:mipmapLevel:"), bytes, row, r, 0);

    public static nint Text(string s) { fixed (byte* p = System.Text.Encoding.UTF8.GetBytes(s + "\0")) return Class("NSString").Call("stringWithUTF8String:", (nint)p); }
    public static string Words(nint nsString) => nsString == 0 ? "" : Marshal.PtrToStringUTF8(nsString.Call("UTF8String")) ?? "";

    [DllImport(CF)] static extern nint CFStringCreateWithCString(nint alloc, string s, uint encoding);
    public static nint Key(string s) => CFStringCreateWithCString(0, s, 0x08000100);
    [DllImport(CF)] public static extern void CFRelease(nint o);
    [DllImport(CF)] public static extern nint CFArrayGetCount(nint a);
    [DllImport(CF)] public static extern nint CFArrayGetValueAtIndex(nint a, nint i);
    [DllImport(CF)] public static extern nint CFDictionaryGetValue(nint d, nint key);
    [DllImport(CF)] static extern bool CFNumberGetValue(nint n, nint type, out double v);
    public static double Number(nint dictionary, nint key) => CFDictionaryGetValue(dictionary, key) is not 0 and var n && CFNumberGetValue(n, 13, out double v) ? v : 0;

    [DllImport(CG)] public static extern nint CGWindowListCopyWindowInfo(uint options, uint relative);
    [DllImport(CG)] public static extern bool CGRectMakeWithDictionaryRepresentation(nint d, out CGRect r);
    [DllImport(CG)] public static extern int CGGetActiveDisplayList(uint max, uint* list, out uint count);
    [DllImport(CG)] public static extern CGRect CGDisplayBounds(uint d);
    [DllImport(CG)] public static extern uint CGMainDisplayID();
    [DllImport(CG)] public static extern uint CGDisplayMirrorsDisplay(uint d);
    [DllImport(CG)] public static extern nint CGDisplayCopyDisplayMode(uint d);
    [DllImport(CG)] public static extern nint CGDisplayModeGetPixelWidth(nint m);
    [DllImport(CG)] public static extern nint CGDisplayModeGetWidth(nint m);
    [DllImport(CG)] public static extern void CGDisplayModeRelease(nint m);
    [DllImport(CG)] public static extern bool CGEventSourceButtonState(int state, uint button);
    [DllImport(CG)] static extern nint CGEventCreate(nint source);
    [DllImport(CG)] static extern CGPoint CGEventGetLocation(nint e);
    public static CGPoint Mouse() { nint e = CGEventCreate(0); var p = CGEventGetLocation(e); CFRelease(e); return p; }

    [DllImport(MTL)] public static extern nint MTLCreateSystemDefaultDevice();
    [DllImport(MTL)] public static extern nint MTLCopyAllDevices();

    [StructLayout(LayoutKind.Sequential)] public struct EventType { public uint Class, Kind; }
    [StructLayout(LayoutKind.Sequential)] public struct HotKeyId { public uint Signature, Id; }
    [DllImport(Carbon)] public static extern nint GetApplicationEventTarget();
    [DllImport(Carbon)] public static extern int InstallEventHandler(nint target, delegate* unmanaged<nint, nint, nint, int> f, nint n, EventType* types, nint data, out nint handler);
    [DllImport(Carbon)] public static extern int RegisterEventHotKey(uint code, uint mods, HotKeyId id, nint target, uint options, out nint key);
    [DllImport(Carbon)] public static extern int UnregisterEventHotKey(nint key);
}
