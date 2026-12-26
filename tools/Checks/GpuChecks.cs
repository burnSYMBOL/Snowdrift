using System.Runtime.InteropServices;
using SkiaSharp;
using Snowdrift;
using Snowdrift.Core;
using Snowdrift.Linux;
using Snowdrift.Mac;

namespace Checks;

/// <summary>On a Mac: draws the same frame with Metal (the Mac version) and OpenGL (the Linux version) and compares both with plain drawing.</summary>
static unsafe class GpuChecks
{
    const string GL = "/System/Library/Frameworks/OpenGL.framework/OpenGL";
    [DllImport(GL)] static extern int CGLChoosePixelFormat(int[] a, out nint format, out int n);
    [DllImport(GL)] static extern int CGLCreateContext(nint format, nint share, out nint context);
    [DllImport(GL)] static extern int CGLSetCurrentContext(nint c);
    [DllImport(GL)] static extern void glGenFramebuffersEXT(int n, uint* f);
    [DllImport(GL)] static extern void glBindFramebufferEXT(uint t, uint f);
    [DllImport(GL)] static extern void glGenTextures(int n, uint* t);
    [DllImport(GL)] static extern void glBindTexture(uint k, uint t);
    [DllImport(GL)] static extern void glTexImage2D(uint k, int l, int f, int w, int h, int b, uint fmt, uint type, void* p);
    [DllImport(GL)] static extern void glFramebufferTexture2DEXT(uint a, uint b, uint c, uint t, int l);

    public static int Run(string dir, Action<bool, string> isOk)
    {
        const int w = 1280, h = 720;
        void Save(SKBitmap b, string name) { using var f = File.Create(Path.Combine(dir, name + ".png")); b.Encode(f, SKEncodedImageFormat.Png, 90); }
        var (atlas, batch) = SelfTest.Frame(w, h);
        using var plain = SelfTest.Plain(atlas, batch, w, h); Save(plain, "gpu-plain");
        SKBitmap one;
        using (var metal = new Metal(atlas)) one = metal.Shot(batch, w, h);
        Save(one, "gpu-metal");
        double off = SelfTest.Compare(plain, one);
        isOk(off < 1, $"Metal draws the same as plain drawing (off by {off:0.000} of 255)");

        CGLChoosePixelFormat([8, 24, 11, 8, 0], out nint format, out _);
        CGLCreateContext(format, 0, out nint context); CGLSetCurrentContext(context);
        uint f, t; glGenFramebuffersEXT(1, &f); glBindFramebufferEXT(0x8D40, f);
        glGenTextures(1, &t); glBindTexture(0xDE1, t); glTexImage2D(0xDE1, 0, 0x8058, w, h, 0, 0x80E1, 0x1401, null);
        glFramebufferTexture2DEXT(0x8D40, 0x8CE0, 0xDE1, t, 0);
        nint lib = NativeLibrary.Load(GL);
        using (var gl = new Gl(atlas, n => NativeLibrary.TryGetExport(lib, n, out var p) ? p : 0))
        {
            gl.Draw(batch, w, h); gl.Draw(batch, w, h);
            using var two = gl.Read(w, h); Save(two, "gpu-opengl");
            off = SelfTest.Compare(one, two);
            isOk(off < .5, $"OpenGL draws the same as Metal (off by {off:0.000} of 255) on {gl.Card}");
        }
        CGLSetCurrentContext(0);
        return 0;
    }
}
