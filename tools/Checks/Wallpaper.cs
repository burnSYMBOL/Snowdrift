using SkiaSharp;
using Snowdrift.Core;

namespace Checks;

/// <summary>An invented desktop to show the effects on: hills, trees and two plain windows.</summary>
static class Wallpaper
{
    public static void Draw(SKCanvas c, int w, int h, Effect mood)
    {
        SKColor[] sky = mood switch
        {
            Effect.Leaves => [new(92, 128, 170), new(214, 176, 140), new(244, 206, 150)],
            Effect.Fireflies => [new(8, 14, 36), new(18, 38, 66), new(36, 72, 84)],
            Effect.Rain => [new(52, 64, 82), new(80, 96, 116), new(120, 134, 148)],
            _ => [new(12, 22, 54), new(34, 62, 114), new(96, 132, 182)],
        };
        SKColor[] hills = mood switch
        {
            Effect.Leaves => [new(176, 122, 84), new(134, 78, 48), new(92, 52, 34)],
            Effect.Fireflies => [new(22, 50, 60), new(14, 36, 42), new(8, 22, 28)],
            Effect.Rain => [new(78, 92, 104), new(56, 70, 80), new(38, 50, 58)],
            _ => [new(62, 92, 144), new(36, 58, 100), new(20, 36, 70)],
        };
        using var p = new SKPaint { IsAntialias = true };
        using (var g = SKShader.CreateLinearGradient(new(0, 0), new(0, h), sky, null, SKShaderTileMode.Clamp)) { p.Shader = g; c.DrawRect(0, 0, w, h, p); p.Shader = null; }
        for (int k = 0; k < 3; k++)
        {
            float Y(float x) => h * (.62f + k * .13f + .05f * MathF.Sin(x / w * (6 - k) + k * 2.1f) + .02f * MathF.Sin(x / w * 15 + k));
            p.Color = hills[k];
            using var hill = new SKPath(); hill.MoveTo(0, h);
            for (int x = 0; x <= w + 10; x += 10) hill.LineTo(x, Y(x));
            hill.LineTo(w, h); hill.Close(); c.DrawPath(hill, p);
            var r = new Random(k + 5);
            for (int i = 0; i < 34 - k * 8; i++)
            {
                float x = (float)r.NextDouble() * w, t = h * (.05f + .035f * k) * (.7f + .6f * (float)r.NextDouble()), b = Y(x) + 6;
                using var tree = new SKPath();
                for (int j = 0; j < 4; j++) { float top = b - t + j * t * .2f, half = t * (.1f + .06f * j); tree.MoveTo(x, top); tree.LineTo(x + half, top + t * .36f); tree.LineTo(x - half, top + t * .36f); tree.Close(); }
                c.DrawPath(tree, p);
            }
        }
    }

    public static void Window(SKCanvas c, Box b, bool dark)
    {
        using var p = new SKPaint { IsAntialias = true };
        using (var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 14)) { p.Color = new(0, 0, 0, 110); p.MaskFilter = blur; c.DrawRoundRect(b.X, b.Y + 8, b.W, b.H, 9, 9, p); p.MaskFilter = null; }
        SKColor face = dark ? new(30, 34, 46) : new(248, 250, 253), title = dark ? new(40, 45, 60) : new(228, 234, 243), ink = dark ? new(70, 78, 100) : new(212, 220, 232), mark = dark ? new(200, 208, 224) : new(70, 80, 98);
        c.Save();
        using (var clip = new SKRoundRect(SKRect.Create(b.X, b.Y, b.W, b.H), 9)) c.ClipRoundRect(clip, antialias: true);
        p.Color = face; c.DrawRect(b.X, b.Y, b.W, b.H, p);
        p.Color = title; c.DrawRect(b.X, b.Y, b.W, 34, p);
        p.Color = ink;
        c.DrawRoundRect(b.X + 14, b.Y + 13, 130, 9, 4, 4, p);
        c.DrawRoundRect(b.X + 22, b.Y + 56, 150, b.H - 80, 8, 8, p);
        for (int i = 0; b.Y + 66 + i * 30 < b.Bottom - 20; i++) c.DrawRoundRect(b.X + 196, b.Y + 64 + i * 30, (b.W - 230) * (.55f + .43f * MathF.Abs(MathF.Sin(i * 2.3f))), 10, 5, 5, p);
        c.Restore();
        p.Color = mark; p.Style = SKPaintStyle.Stroke; p.StrokeWidth = 1.3f;
        float y = b.Y + 17, x = b.Right - 24;
        c.DrawLine(x - 5, y - 5, x + 5, y + 5, p); c.DrawLine(x + 5, y - 5, x - 5, y + 5, p); c.DrawRect(x - 51, y - 5, 10, 10, p); c.DrawLine(x - 97, y, x - 87, y, p);
    }
}
