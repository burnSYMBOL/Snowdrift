using SkiaSharp;
using Snowdrift.Core;

// IconGen <app.ico> <icon.png>: the Windows icon, and a large picture for macOS and Linux.
int[] sizes = [16, 20, 24, 32, 48, 64, 128, 256];
var pngs = sizes.Select(n => Make(n, 0)).ToArray();
File.WriteAllBytes(args[1], Make(1024, .09f)); // with the margin macOS icons have
Write();

static byte[] Make(int n, float edge)
{
    using var b = new SKBitmap(new SKImageInfo(n, n, SKColorType.Bgra8888, SKAlphaType.Premul));
    using var c = new SKCanvas(b);
    c.Clear();
    c.Translate(n * edge, n * edge); c.Scale(1 - 2 * edge);
    using var sky = SKShader.CreateLinearGradient(new(0, 0), new(0, n), [new(88, 178, 246), new(28, 84, 170)], SKShaderTileMode.Clamp);
    using var p = new SKPaint { IsAntialias = true, Shader = sky };
    c.DrawRoundRect(0, 0, n, n, n * .23f, n * .23f, p);
    using var flake = FlakeArt.Render(new(n <= 32 ? FlakeDesign.Crisp : FlakeDesign.Classic, 0xFFFFFFFF, false, Math.Max(n, 16)));
    float m = n * .1f;
    using var img = SKImage.FromBitmap(flake);
    c.DrawImage(img, SKRect.Create(m, m, n - 2 * m, n - 2 * m), new SKSamplingOptions(SKCubicResampler.Mitchell));
    c.Flush();
    using var d = b.Encode(SKEncodedImageFormat.Png, 100);
    return d.ToArray();
}

void Write()
{
using var w = new BinaryWriter(File.Create(args[0]));
w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
int at = 6 + 16 * sizes.Length;
for (int i = 0; i < sizes.Length; i++)
{
    w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); w.Write((short)0); w.Write((short)1); w.Write((short)32);
    w.Write(pngs[i].Length); w.Write(at); at += pngs[i].Length;
}
foreach (var p in pngs) w.Write(p);
}
