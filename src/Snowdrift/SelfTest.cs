using System.Diagnostics;
using SkiaSharp;
using Snowdrift.Core;

namespace Snowdrift;

/// <summary>Draws one frame with this computer's graphics card and again without it, and compares them: Snowdrift --selftest picture.png</summary>
static class SelfTest
{
    /// <summary>The average difference per color, 0..255. The two ways differ slightly at soft edges.</summary>
    public static double Compare(SKBitmap a, SKBitmap b)
    {
        long sum = 0;
        var x = a.GetPixelSpan(); var y = b.GetPixelSpan();
        for (int i = 0; i < x.Length; i++) sum += Math.Abs(x[i] - y[i]);
        return (double)sum / x.Length;
    }

    public static (Atlas Atlas, Batch Batch) Frame(int w, int h)
    {
        var s = new SnowSettings { CharacterOften = HowOften.Often, PileUp = true };
        var scene = new SnowScene(4);
        SceneWindow[] windows = [new(1, new(w / 3, h / 3, w / 2, h / 2), true, true), new(2, new(w / 12, h / 6, w / 2, h / 2), true, true)];
        for (int i = 0; i < 30 * 60; i++) scene.Step(s, 1 / 30f, w, h, 1, h, null, windows);
        var atlas = new Atlas(); atlas.Use(s);
        var batch = new Batch(atlas);
        batch.Begin();
        scene.Draw(batch, s, new(0, 0, w, h), new(0, 0, w, h), 1, h, [new(w - 200, 40, 160, 120)], SnowScene.ColorsOf(s), true);
        batch.End();
        return (atlas, batch);
    }

    public static SKBitmap Plain(Atlas atlas, Batch batch, int w, int h)
    {
        var b = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var c = new SKCanvas(b);
        c.Clear();
        using var p = new SkiaPainter(atlas);
        p.Paint(c, batch);
        c.Flush();
        return b;
    }

    public static int Run(string picture)
    {
        const int w = 1280, h = 720;
        try
        {
            using var desktop = Os.Desktop();
            Console.WriteLine($"Screens: {string.Join("; ", desktop.Screens())}");
            desktop.Look();
            var (atlas, batch) = Frame(w, h);
            using var gpu = desktop.OpenGpu(atlas);
            using var shot = gpu.Shot(batch, w, h);
            using (var f = File.Create(picture)) shot.Encode(f, SKEncodedImageFormat.Png, 90);
            using var plain = Plain(atlas, batch, w, h);
            double off = Compare(shot, plain);
            var clock = Stopwatch.StartNew();
            for (int i = 0; i < 20; i++) gpu.Shot(batch, w, h).Dispose();
            Console.WriteLine($"{gpu.Name}: {batch.Quads} pieces in {batch.Parts.Count} draws, off by {off:0.00} of 255, {clock.Elapsed.TotalMilliseconds / 20:0.0} ms");
            bool empty = plain.GetPixelSpan().IndexOfAnyExcept((byte)0) < 0;
            return off < 2.5 && !empty ? 0 : 1;
        }
        catch (Exception e) { Console.WriteLine(e); return 1; }
    }
}
