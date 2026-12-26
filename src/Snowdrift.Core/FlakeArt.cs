using SkiaSharp;

namespace Snowdrift.Core;

/// <summary>Which picture a flake needs. Pictures come in a few sizes so small flakes stay crisp.</summary>
public readonly record struct SpriteKey(FlakeDesign Design, uint Color, bool Outline, int Pixels, byte Frame = 0, byte Blur = 0, bool Lit = false)
{
    static readonly int[] Sizes = [4, 8, 16, 32, 64, 128, 256, 512];

    public static int PixelsFor(double size)
    {
        foreach (var s in Sizes) if (s >= size) return s;
        return Sizes[^1];
    }
}

/// <summary>Draws every flake design from scratch at any size.</summary>
public static partial class FlakeArt
{
    public static string NameOf(FlakeDesign d) => d switch
    {
        FlakeDesign.SoftDot => "Soft dot",
        FlakeDesign.RoundDot => "Round dot",
        FlakeDesign.Custom => "My picture",
        FlakeDesign.RealFlake => "Real snow",
        _ => d.ToString(),
    };

    /// <summary>A square premultiplied BGRA picture of the flake. The caller disposes it.</summary>
    public static SKBitmap Render(SpriteKey key, SKBitmap? custom = null)
    {
        if (key.Pixels < 64)
        {
            // Tiny flakes are drawn large and shrunk well, so they stay soft and round instead of blocky.
            using var large = RenderAt(key, key.Pixels * (key.Pixels < 16 ? 16 : 4), custom);
            return large.Resize(new SKImageInfo(key.Pixels, key.Pixels, SKColorType.Bgra8888, SKAlphaType.Premul), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }
        return RenderAt(key, key.Pixels, custom);
    }

    static SKBitmap RenderAt(SpriteKey key, int n, SKBitmap? custom)
    {
        int shown = key.Pixels;
        var bmp = new SKBitmap(new SKImageInfo(n, n, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Transparent);
        if (key.Design == FlakeDesign.Custom)
        {
            if (custom != null)
            {
                float k = Math.Min((float)n / custom.Width, (float)n / custom.Height);
                float w = custom.Width * k, h = custom.Height * k;
                using var img = SKImage.FromBitmap(custom);
                canvas.DrawImage(img, SKRect.Create((n - w) / 2, (n - h) / 2, w, h), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
            }
            canvas.Flush();
            return bmp;
        }

        canvas.Translate(n / 2f, n / 2f);
        canvas.Scale(n / 100f * 0.92f); // designs live in a -50..50 box; the rest is room for the outline
        var color = new SKColor(key.Color);
        // Out of focus: a little for far flakes, more for the ones right in front of the camera.
        using var focus = key.Blur == 0 ? null : SKImageFilter.CreateBlur(key.Blur * 1.7f, key.Blur * 1.7f);
        using var focusPaint = new SKPaint { ImageFilter = focus };
        if (focus != null) { canvas.Scale(.9f); canvas.SaveLayer(focusPaint); }
        if (key.Outline)
        {
            // A soft blue-grey edge, so white flakes can be seen on white windows too.
            color.ToHsl(out _, out _, out float light);
            var edge = light > 45 ? new SKColor(36, 74, 128) : new SKColor(255, 255, 255);
            // Tiny pictures need a relatively wider edge to show at all.
            float soft = shown <= 16 ? 5 : shown <= 32 ? 3.6f : 2.6f;
            using var filter = SKImageFilter.CreateDropShadowOnly(0, 0, soft, soft, edge);
            using var layer = new SKPaint { ImageFilter = filter };
            // Twice, because a blurred thin line is very faint.
            for (int i = 0; i < 2; i++)
            {
                canvas.SaveLayer(layer);
                Draw(canvas, key.Design, SKColors.Black, shown, key.Frame);
                canvas.Restore();
            }
        }
        if (key.Lit && key.Design != FlakeDesign.RealFlake)
        {
            // A soft halo, then light from the upper left and cool shade on the lower right.
            using var halo = SKShader.CreateRadialGradient(new SKPoint(0, 0), 50, [color.WithAlpha(70), color.WithAlpha(0)], SKShaderTileMode.Clamp);
            using var hp = new SKPaint { Shader = halo, IsAntialias = true };
            canvas.DrawCircle(0, 0, 50, hp);
            canvas.SaveLayer();
            Draw(canvas, key.Design, color, shown, key.Frame);
            using var light = SKShader.CreateLinearGradient(new SKPoint(-32, -36), new SKPoint(32, 38),
                [new SKColor(255, 255, 255, 120), new SKColor(255, 255, 255, 0), new SKColor(30, 58, 104, 120)], [0, .45f, 1], SKShaderTileMode.Clamp);
            using var lp = new SKPaint { Shader = light, BlendMode = SKBlendMode.SrcATop };
            canvas.DrawRect(-60, -60, 120, 120, lp);
            canvas.Restore();
        }
        else Draw(canvas, key.Design, color, shown, key.Frame);
        if (focus != null) canvas.Restore();
        canvas.Flush();
        return bmp;
    }

    static void Draw(SKCanvas c, FlakeDesign design, SKColor color, int pixels, byte frame)
    {
        // Thin lines vanish on tiny flakes, so they get bolder as the picture gets smaller.
        float bold = pixels <= 16 ? 2.1f : pixels <= 32 ? 1.5f : pixels <= 64 ? 1.15f : 1f;
        using var line = new SKPaint { IsAntialias = true, Color = color, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };
        using var fill = new SKPaint { IsAntialias = true, Color = color };

        void Line(float w, float x1, float y1, float x2, float y2) { line.StrokeWidth = w * bold; c.DrawLine(x1, y1, x2, y2, line); }
        // A pair of twigs leaving the arm at height y (arms point up, so y is negative).
        void Twigs(float w, float y, float len, float angle = 60)
        {
            float dx = len * MathF.Sin(angle * MathF.PI / 180), dy = len * MathF.Cos(angle * MathF.PI / 180);
            Line(w, 0, y, dx, y - dy); Line(w, 0, y, -dx, y - dy);
        }
        void Arms(int count, Action arm)
        {
            for (int i = 0; i < count; i++) { c.Save(); c.RotateDegrees(i * 360f / count); arm(); c.Restore(); }
        }
        void Hexagon(float r, float w, float turn = 0)
        {
            using var p = Polygon(6, r, r, turn);
            line.StrokeWidth = w * bold; c.DrawPath(p, line);
        }
        void Diamond(float y, float w, float h)
        {
            using var b = new SKPath();
            b.MoveTo(0, y - h); b.LineTo(w, y); b.LineTo(0, y + h); b.LineTo(-w, y); b.Close();
            c.DrawPath(b, fill);
        }

        switch (design)
        {
            case FlakeDesign.Classic:
                Arms(6, () => { Line(4.2f, 0, 0, 0, -46); Twigs(3.6f, -20, 13); Twigs(3.4f, -32, 11); });
                break;
            case FlakeDesign.Fern:
                Arms(6, () =>
                {
                    Line(2.8f, 0, 0, 0, -47);
                    float[] len = [6, 11, 15, 13, 10, 6.5f];
                    for (int i = 0; i < len.Length; i++) Twigs(2f, -11 - i * 6f, len[i], 58);
                });
                Hexagon(7, 2f);
                break;
            case FlakeDesign.Lace:
                Arms(6, () =>
                {
                    Line(2.6f, 0, -9, 0, -42); Twigs(2.2f, -24, 12); Twigs(2.2f, -33, 7);
                    c.DrawCircle(0, -45, 3f * MathF.Min(bold, 1.4f), fill);
                });
                Hexagon(11, 2.4f); Hexagon(22, 2f);
                break;
            case FlakeDesign.Plate:
                Hexagon(45, 3f); Hexagon(30, 2f); Hexagon(13, 2.4f, 30);
                Arms(6, () => { Line(2.4f, 0, -13, 0, -45); Twigs(1.8f, -30, 9, 60); });
                using (var p = Polygon(6, 45, 45, 0))
                {
                    fill.Color = color.WithAlpha(60); c.DrawPath(p, fill);
                }
                break;
            case FlakeDesign.Needle:
                Arms(12, () => Line(1.8f, 0, 0, 0, -28));
                Arms(6, () => { Line(2.4f, 0, 0, 0, -47); c.DrawCircle(0, -28, 2.6f * bold, fill); });
                c.DrawCircle(0, 0, 5, fill);
                break;
            case FlakeDesign.Compass:
                Arms(6, () => { Diamond(-25, 5.5f, 22); });
                c.RotateDegrees(30);
                Arms(6, () => { Diamond(-15, 3.2f, 12); });
                break;
            case FlakeDesign.Bloom:
                Arms(6, () =>
                {
                    line.StrokeWidth = 2.6f * bold;
                    c.DrawOval(0, -26, 8.5f, 18, line);
                    Line(2f, 0, -10, 0, -36); Twigs(1.7f, -22, 6.5f, 50);
                });
                c.DrawCircle(0, 0, 5.5f, fill);
                break;
            case FlakeDesign.Crisp:
                Arms(6, () => { Line(7.5f, 0, 0, 0, -43); Twigs(6.5f, -24, 14, 55); });
                break;
            case FlakeDesign.SoftDot:
                using (var shader = SKShader.CreateRadialGradient(new SKPoint(0, 0), 46,
                    [color, color.WithAlpha((byte)(color.Alpha * .82)), color.WithAlpha(0)], [0, .42f, 1], SKShaderTileMode.Clamp))
                {
                    fill.Shader = shader; c.DrawCircle(0, 0, 46, fill); fill.Shader = null;
                }
                break;
            case FlakeDesign.RoundDot:
                c.DrawCircle(0, 0, 38, fill);
                break;
            case FlakeDesign.Clump:
                using (var soft = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 3.5f))
                {
                    fill.MaskFilter = soft;
                    foreach (var (x, y, r) in new[] { (-14f, -8f, 19f), (13f, -14f, 17f), (17f, 11f, 16f), (-6f, 17f, 19f), (1f, 0f, 20f), (-27f, 8f, 9f), (4f, -31f, 8f) })
                        c.DrawCircle(x, y, r, fill);
                    fill.MaskFilter = null;
                }
                break;
            case FlakeDesign.Sparkle:
                using (var glow = SKShader.CreateRadialGradient(new SKPoint(0, 0), 30, [color.WithAlpha(150), color.WithAlpha(0)], SKShaderTileMode.Clamp))
                {
                    fill.Shader = glow; c.DrawCircle(0, 0, 30, fill); fill.Shader = null;
                }
                using (var p = Polygon(4, 48, 7.5f, 0)) c.DrawPath(p, fill);
                using (var p = Polygon(4, 22, 7, 45)) c.DrawPath(p, fill);
                break;
            case FlakeDesign.Star:
                using (var round = SKPathEffect.CreateCorner(6))
                using (var p = Polygon(5, 46, 22, 0))
                {
                    fill.PathEffect = round; c.DrawPath(p, fill); fill.PathEffect = null;
                }
                break;
            case >= FlakeDesign.RealFlake:
                DrawScene(c, design, color, frame, bold);
                break;
            case FlakeDesign.Heart:
                using (var b = new SKPath())
                {
                    b.MoveTo(0, 41);
                    b.CubicTo(-62, -2, -40, -43, -17, -38); b.CubicTo(-7, -36, -2, -28, 0, -21);
                    b.CubicTo(2, -28, 7, -36, 17, -38); b.CubicTo(40, -43, 62, -2, 0, 41);
                    b.Close();
                    c.DrawPath(b, fill);
                }
                break;
        }
    }

    /// <summary>A star with the given number of points; equal radii with 6 points give a hexagon.</summary>
    static SKPath Polygon(int points, float outer, float inner, float turn)
    {
        bool plain = outer == inner;
        int n = plain ? points : points * 2;
        var b = new SKPath();
        for (int i = 0; i < n; i++)
        {
            float r = plain || i % 2 == 0 ? outer : inner, a = (turn + i * 360f / n) * MathF.PI / 180;
            float x = r * MathF.Sin(a), y = -r * MathF.Cos(a);
            if (i == 0) b.MoveTo(x, y); else b.LineTo(x, y);
        }
        b.Close();
        return b;
    }
}
