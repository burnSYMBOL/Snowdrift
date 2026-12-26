using SkiaSharp;

namespace Snowdrift.Core;

/// <summary>Real snow, leaves, fireflies, rain, light bulbs and the three characters. All in a -50..50 box.</summary>
static partial class FlakeArt
{
    public const int RealFlakes = 8;
    /// <summary>Characters wave in this many steps; the same steps again with closed eyes follow.</summary>
    public const int WaveFrames = 6;

    static SKColor Mix(SKColor a, SKColor b, float t) => new((byte)(a.Red + (b.Red - a.Red) * t), (byte)(a.Green + (b.Green - a.Green) * t), (byte)(a.Blue + (b.Blue - a.Blue) * t), a.Alpha);

    static void DrawScene(SKCanvas c, FlakeDesign design, SKColor color, byte frame, float bold)
    {
        using var fill = new SKPaint { IsAntialias = true, Color = color };
        using var line = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };
        bool shadow = color.Red == 0 && color.Green == 0 && color.Blue == 0; // drawing the outline: shape only

        void Mirrored(float[] half, SKColor col, float corner)
        {
            using var p = new SKPath();
            p.MoveTo(half[0], half[1]);
            for (int i = 2; i < half.Length; i += 2) p.LineTo(half[i], half[i + 1]);
            for (int i = half.Length - 2; i >= 2; i -= 2) p.LineTo(-half[i], half[i + 1]);
            p.Close();
            using var round = SKPathEffect.CreateCorner(corner);
            fill.PathEffect = round; fill.Color = col;
            // Each leaf is lighter on one side, as if it catches the sun.
            using var sun = SKShader.CreateLinearGradient(new(-34, -30), new(34, 34), [Mix(col, SKColors.White, .22f), col, Mix(col, new(60, 20, 10), .3f)], null, SKShaderTileMode.Clamp);
            if (!shadow) fill.Shader = sun;
            c.DrawPath(p, fill);
            fill.PathEffect = null; fill.Shader = null;
        }
        void Vein(float w, float x1, float y1, float x2, float y2) { line.Color = Mix(color, new(60, 20, 10), .5f); line.StrokeWidth = w * bold; c.DrawLine(x1, y1, x2, y2, line); }
        void Pair(float y, float x2, float y2) { Vein(1.2f, 0, y, x2, y2); Vein(1.2f, 0, y, -x2, y2); }

        switch (design)
        {
            case FlakeDesign.RealFlake:
            {
                // A real falling flake is a loose clump of many small crystals: airy at the edge, denser inside,
                // lit from above and a little blue underneath.
                var r = new Random(911 + frame * 37);
                float R(float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo);
                c.Save();
                c.RotateRadians(R(0, 6)); c.Scale(1, R(.68f, .95f)); // never quite round
                using (var soft = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 7))
                {
                    fill.MaskFilter = soft;
                    fill.Color = Mix(color, new(120, 154, 204), .35f).WithAlpha(150);
                    for (int i = 0; i < 9; i++) { float a = R(0, MathF.Tau), d = R(6, 27); c.DrawCircle(MathF.Cos(a) * d + 1.5f, MathF.Sin(a) * d + 2.5f, R(9, 15), fill); }
                    fill.Color = color.WithAlpha(170);
                    for (int i = 0; i < 7; i++) { float a = R(0, MathF.Tau), d = R(0, 20); c.DrawCircle(MathF.Cos(a) * d - 2, MathF.Sin(a) * d - 3, R(8, 14), fill); }
                    fill.MaskFilter = null;
                }
                for (int i = 0; i < 46; i++)
                {
                    float a = R(0, MathF.Tau), d = 41 * MathF.Pow(R(0, 1), .62f), x = MathF.Cos(a) * d, y = MathF.Sin(a) * d;
                    float arm = R(6, 11) * (1 - d / 90), turn = R(0, 1), flat = R(.45f, 1);
                    float lit = Math.Clamp(.66f - (x + y * 1.4f) / 120 + R(-.15f, .15f), 0, 1);
                    line.Color = Mix(new SKColor(142, 172, 214), color, lit).WithAlpha((byte)R(130, 225));
                    line.StrokeWidth = R(1.3f, 2.3f) * bold;
                    for (int k = 0; k < 6; k++)
                    {
                        float t = turn + k * MathF.PI / 3, ex = MathF.Cos(t) * arm, ey = MathF.Sin(t) * arm * flat;
                        c.DrawLine(x, y, x + ex, y + ey, line);
                        for (int side = -1; side <= 1; side += 2)
                            c.DrawLine(x + ex * .55f, y + ey * .55f, x + ex * .55f + MathF.Cos(t + side) * arm * .32f, y + ey * .55f + MathF.Sin(t + side) * arm * .32f * flat, line);
                    }
                }
                if (bold > 1.8f) { fill.Color = color.WithAlpha(210); c.DrawCircle(-2, -3, 25, fill); } // the tiniest are just a bright, soft speck
                c.Restore();
                break;
            }
            case FlakeDesign.Maple:
                line.Color = Mix(color, new(60, 20, 10), .5f); line.StrokeWidth = 2.6f * bold; c.DrawLine(0, 14, 2, 47, line);
                Mirrored([0, -47, 8, -29, 19, -34, 15, -13, 29, -25, 32, -17, 45, -19, 39, -6, 45, 0, 24, 15, 27, 22, 3, 19], color, 3);
                Vein(1.6f, 0, 18, 0, -36); Pair(16, 31, -11); Pair(17, 18, 16); Pair(-2, 12, -22);
                break;
            case FlakeDesign.Oak:
                line.Color = Mix(color, new(60, 20, 10), .5f); line.StrokeWidth = 2.6f * bold; c.DrawLine(0, 34, 0, 49, line);
                Mirrored([0, -47, 11, -44, 14, -34, 9, -27, 21, -27, 26, -16, 14, -9, 25, -6, 28, 6, 14, 11, 20, 17, 19, 27, 7, 30, 3, 38], color, 9);
                Vein(1.6f, 0, 38, 0, -38); Pair(-14, 17, -20); Pair(5, 19, -1); Pair(22, 13, 19);
                break;
            case FlakeDesign.Birch:
                line.Color = Mix(color, new(60, 20, 10), .5f); line.StrokeWidth = 2.4f * bold; c.DrawLine(0, 30, -2, 48, line);
                Mirrored([0, -47, 6, -34, 10, -34, 14, -22, 19, -20, 21, -8, 26, -4, 25, 8, 27, 14, 20, 22, 17, 28, 0, 33], color, 3);
                Vein(1.6f, 0, 32, 0, -36); Pair(-16, 11, -25); Pair(-3, 17, -14); Pair(10, 20, -1); Pair(22, 17, 13);
                break;
            case FlakeDesign.Ginkgo:
                using (var p = new SKPath())
                {
                    p.MoveTo(0, 24); p.CubicTo(-10, 8, -30, 2, -45, -4); p.CubicTo(-42, -26, -24, -38, -4, -36); p.LineTo(0, -20);
                    p.LineTo(4, -36); p.CubicTo(24, -38, 42, -26, 45, -4); p.CubicTo(30, 2, 10, 8, 0, 24); p.Close();
                    line.Color = Mix(color, new(60, 20, 10), .4f); line.StrokeWidth = 2.6f * bold; c.DrawLine(0, 20, 5, 48, line);
                    using var sun = SKShader.CreateRadialGradient(new(0, 24), 64, [Mix(color, new(60, 20, 10), .18f), color, Mix(color, SKColors.White, .28f)], null, SKShaderTileMode.Clamp);
                    fill.Shader = sun; c.DrawPath(p, fill); fill.Shader = null;
                }
                for (int i = -3; i <= 3; i++) if (i != 0) Vein(.9f, 0, 20, i * 11.5f, -28 + MathF.Abs(i) * 6);
                break;
            case FlakeDesign.Firefly:
            case FlakeDesign.Glow:
            {
                bool fly = design == FlakeDesign.Firefly;
                using var g = SKShader.CreateRadialGradient(new(0, 0), 50, [color.WithAlpha((byte)(fly ? 235 : 190)), color.WithAlpha((byte)(fly ? 110 : 70)), color.WithAlpha((byte)(fly ? 34 : 18)), color.WithAlpha(0)], [0, .22f, .55f, 1], SKShaderTileMode.Clamp);
                fill.Shader = g; c.DrawCircle(0, 0, 50, fill); fill.Shader = null;
                if (!fly) break;
                using var core = SKShader.CreateRadialGradient(new(0, 0), 13, [SKColors.White, Mix(color, SKColors.White, .5f), color.WithAlpha(0)], [0, .45f, 1], SKShaderTileMode.Clamp);
                fill.Shader = core; c.DrawCircle(0, 0, 13, fill); fill.Shader = null;
                break;
            }
            case FlakeDesign.Drop:
            {
                // Bright at the front end, fading out behind: a drop on a camera's slow shutter.
                using var g = SKShader.CreateLinearGradient(new(0, -50), new(0, 50), [color.WithAlpha(0), color.WithAlpha(150), color], [0, .7f, 1], SKShaderTileMode.Clamp);
                fill.Shader = g; c.DrawRoundRect(-22, -50, 44, 100, 22, 8, fill); fill.Shader = null;
                break;
            }
            case FlakeDesign.Bulb:
            {
                // Frame 0 is switched off, 1 is lit. It hangs from the top of the box.
                var glass = frame == 0 ? Mix(color, new(24, 28, 40), .5f) : color;
                using var p = new SKPath();
                p.MoveTo(-13, -22); p.CubicTo(-32, 0, -20, 36, 0, 48); p.CubicTo(20, 36, 32, 0, 13, -22); p.Close();
                using var g = SKShader.CreateRadialGradient(new(0, 4), 44, [frame == 0 ? Mix(glass, SKColors.White, .15f) : Mix(color, SKColors.White, .8f), glass], [0, .8f], SKShaderTileMode.Clamp);
                fill.Shader = g; c.DrawPath(p, fill); fill.Shader = null;
                fill.Color = SKColors.White.WithAlpha(150); c.Save(); c.RotateDegrees(18, -10, 2); c.DrawOval(-10, 2, 3.4f, 9, fill); c.Restore();
                fill.Color = new(28, 74, 46); c.DrawRoundRect(-13, -48, 26, 28, 5, 5, fill);
                fill.Color = new(56, 118, 78); c.DrawRoundRect(-9, -46, 6, 24, 3, 3, fill);
                break;
            }
            case FlakeDesign.Snowman: case FlakeDesign.Reindeer: case FlakeDesign.Santa:
                DrawCharacter(c, design, frame);
                break;
        }
    }

    static void DrawCharacter(SKCanvas c, FlakeDesign who, byte frame)
    {
        bool blink = frame >= WaveFrames;
        float wave = MathF.Sin(frame % WaveFrames / (float)WaveFrames * MathF.Tau); // -1..1
        using var f = new SKPaint { IsAntialias = true };
        using var l = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };

        void Ball(float x, float y, float rx, float ry, SKColor light, SKColor dark)
        {
            using var g = SKShader.CreateRadialGradient(new(x - rx * .35f, y - ry * .45f), Math.Max(rx, ry) * 1.7f, [light, dark], SKShaderTileMode.Clamp);
            f.Shader = g; c.DrawOval(x, y, rx, ry, f); f.Shader = null;
        }
        void Dot(float x, float y, float rx, float ry, SKColor col) { f.Color = col; c.DrawOval(x, y, rx, ry, f); }
        void Stroke(float w, SKColor col, params float[] p)
        {
            l.StrokeWidth = w; l.Color = col;
            using var path = new SKPath(); path.MoveTo(p[0], p[1]);
            for (int i = 2; i < p.Length; i += 2) path.LineTo(p[i], p[i + 1]);
            using var round = SKPathEffect.CreateCorner(w); l.PathEffect = round;
            c.DrawPath(path, l); l.PathEffect = null;
        }
        void Eyes(float x, float y, float r)
        {
            foreach (int side in new[] { -1, 1 })
                if (blink) { l.StrokeWidth = 1.5f; l.Color = new(42, 30, 34); using var lid = new SKPath(); lid.MoveTo(side * x - r, y); lid.QuadTo(side * x, y + r * .9f, side * x + r, y); c.DrawPath(lid, l); }
                else
                {
                    Dot(side * x, y, r, r * 1.2f, new(38, 26, 32));
                    Dot(side * x - r * .3f, y - r * .45f, r * .42f, r * .42f, SKColors.White);
                    Dot(side * x + r * .32f, y + r * .5f, r * .2f, r * .2f, new(255, 255, 255, 190));
                }
        }
        void Cheeks(float x, float y, byte a = 130) { Dot(-x, y, 4, 2.7f, new(255, 118, 128, a)); Dot(x, y, 4, 2.7f, new(255, 118, 128, a)); }
        void Smile(float y, float w) { l.StrokeWidth = 1.5f; l.Color = new(70, 40, 44); using var s = new SKPath(); s.MoveTo(-w, y); s.QuadTo(0, y + w * 1.1f, w, y); c.DrawPath(s, l); }
        void Scarf(float y, float w, SKColor a, SKColor b)
        {
            Stroke(6, a, -w, y, 0, y + 4, w, y);
            Stroke(6, a, w * .45f, y + 2, w * .62f, y + 15);
            Stroke(1.6f, b, w * .36f, y + 9.5f, w * .8f, y + 8.5f); Stroke(1.6f, b, w * .4f, y + 13.5f, w * .85f, y + 12.5f);
            foreach (float x in new[] { -.7f, -.25f, .2f }) Stroke(1.6f, b, w * x, y + 1.2f, w * x + 1.5f, y + 6);
        }

        switch (who)
        {
            case FlakeDesign.Snowman:
            {
                SKColor snow = new(255, 255, 255), shade = new(176, 204, 236), twig = new(112, 74, 48);
                Stroke(2.4f, twig, -19, 18, -33, 8); Stroke(1.8f, twig, -30, 10, -37, 11); Stroke(1.8f, twig, -30, 10, -34, 2);
                float ax = 34 + wave * 4, ay = -2 - MathF.Abs(wave) * 2;
                Stroke(2.4f, twig, 19, 18, ax, ay); Stroke(1.8f, twig, ax - 3, ay + 4, ax + 5, ay + 1); Stroke(1.8f, twig, ax - 3, ay + 4, ax - 2, ay - 6);
                Ball(0, 29, 25, 21, snow, shade); Ball(0, -5, 20.5f, 19, snow, shade);
                foreach (float y in new[] { 24f, 33, 42 }) Dot(0, y, 2, 2, new(52, 48, 60));
                Scarf(12, 17, new(226, 52, 60), new(255, 214, 214));
                Eyes(7.5f, -7, 3); Cheeks(13, 0); Smile(3.5f, 4.5f);
                f.Color = new(255, 142, 44); using (var nose = new SKPath()) { nose.MoveTo(-1.5f, -3.5f); nose.LineTo(12, .5f); nose.LineTo(-1.5f, 2.2f); nose.Close(); using var rn = SKPathEffect.CreateCorner(2); f.PathEffect = rn; c.DrawPath(nose, f); f.PathEffect = null; }
                // A little top hat, worn slightly askew.
                c.Save(); c.Translate(2, -21); c.RotateDegrees(9);
                f.Color = new(74, 80, 116); c.DrawRoundRect(-11, -20, 22, 21, 3, 3, f); c.DrawRoundRect(-17, -2.5f, 34, 5, 2.5f, 2.5f, f);
                f.Color = new(226, 52, 60); c.DrawRect(-11, -7, 22, 4.6f, f);
                Dot(5, -8, 3.4f, 2, new(60, 170, 92)); Dot(9, -6, 3.2f, 2, new(60, 170, 92)); Dot(7, -5, 1.6f, 1.6f, new(255, 210, 90));
                c.Restore();
                break;
            }
            case FlakeDesign.Reindeer:
            {
                SKColor fur = new(196, 138, 92), dark = new(150, 96, 60), cream = new(250, 228, 200), horn = new(122, 82, 54);
                foreach (int s in new[] { -1, 1 })
                {
                    Stroke(3.2f, horn, s * 8, -24, s * 14, -36, s * 13, -47); Stroke(2.7f, horn, s * 13, -35, s * 23, -42); Stroke(2.5f, horn, s * 10.5f, -29, s * 21, -31);
                    c.Save(); c.Translate(s * 19, -17); c.RotateDegrees(s * (24 + (s > 0 ? wave * 5 : 0)));
                    Dot(0, 0, 8.5f, 4.6f, dark); Dot(-s, .3f, 5.4f, 2.6f, new(244, 178, 170)); c.Restore();
                }
                Ball(0, 33, 19, 19, fur, dark); Dot(0, 37, 11, 13, cream);
                Ball(-15, 34, 5, 9, fur, dark); // resting front leg
                Dot(-15, 42, 4.6f, 3.6f, new(92, 60, 44));
                c.Save(); c.Translate(15, 26); c.RotateDegrees(-142 + wave * 16); Ball(0, 9, 5, 11, fur, dark); Dot(0, 18, 4.6f, 3.8f, new(92, 60, 44)); c.Restore();
                Ball(0, -7, 21, 19.5f, new(210, 152, 104), dark);
                Dot(0, 3, 13.5f, 9.5f, cream);
                Scarf(14, 15, new(46, 158, 92), new(226, 255, 232));
                Eyes(9, -9, 3.6f); Cheeks(15.5f, -1, 120); Smile(6, 3.6f);
                using (var glow = SKShader.CreateRadialGradient(new(0, -.5f), 13, [new(255, 70, 60, 150), new(255, 70, 60, 0)], SKShaderTileMode.Clamp)) { f.Color = SKColors.White; f.Shader = glow; c.DrawCircle(0, -.5f, 13, f); f.Shader = null; }
                f.Color = SKColors.White; Ball(0, -.5f, 5.4f, 4.7f, new(255, 118, 104), new(214, 28, 36)); Dot(-1.8f, -2.3f, 1.6f, 1.1f, new(255, 255, 255, 220));
                break;
            }
            default:
            {
                SKColor red = new(238, 60, 62), deep = new(176, 26, 40), white = new(255, 255, 255), puff = new(224, 232, 244), skin = new(255, 220, 194);
                Ball(0, 34, 24, 20, red, deep);
                f.Color = new(48, 40, 48); c.DrawRect(-23.5f, 36, 47, 5.4f, f); f.Color = new(255, 206, 84); c.DrawRoundRect(-5, 34.6f, 10, 8, 2, 2, f); f.Color = new(48, 40, 48); c.DrawRect(-2.4f, 37, 4.8f, 3.2f, f);
                Stroke(9, deep, -18, 24, -27, 34); Dot(-27, 36, 5.2f, 5, new(46, 150, 88));
                float hx = 33 + wave * 4.5f, hy = 2 - MathF.Abs(wave) * 2;
                Stroke(9, red, 18, 24, hx - 2, hy + 8); Stroke(10, white, hx - 3.2f, hy + 10, hx - 2.4f, hy + 7.4f); Dot(hx, hy, 5.8f, 6, new(46, 150, 88)); Dot(hx - 5, hy + 2, 2.4f, 3, new(46, 150, 88));
                Ball(0, -6, 19, 18, skin, new(244, 186, 158));
                // Beard: a fluffy cloud, then the face again on top of it.
                foreach (var (x, y, r) in new[] { (-16f, 2f, 7f), (16f, 2f, 7f), (-13f, 11f, 8f), (13f, 11f, 8f), (-5f, 17f, 8.5f), (6f, 17f, 8.5f), (0f, 9f, 11f) }) Ball(x, y, r, r, white, puff);
                Dot(0, -5, 13.5f, 8, skin);
                Eyes(6.8f, -7, 3); Cheeks(11.5f, -1, 150);
                Ball(-5, 3.4f, 6.4f, 3.4f, white, puff); Ball(5, 3.4f, 6.4f, 3.4f, white, puff);
                f.Color = white; Ball(0, -.6f, 3.6f, 3, new(255, 178, 158), new(238, 128, 118));
                l.StrokeWidth = 1.6f; l.Color = new(196, 62, 70); using (var m = new SKPath()) { m.MoveTo(-3, 7); m.QuadTo(0, 10, 3, 7); c.DrawPath(m, l); }
                using (var hat = new SKPath())
                {
                    hat.MoveTo(-18, -16); hat.CubicTo(-14, -38, 2, -48, 16, -41); hat.CubicTo(25, -36, 28, -28, 28, -22); hat.CubicTo(22, -29, 17, -28, 18, -16); hat.Close();
                    using var g = SKShader.CreateLinearGradient(new(-14, -44), new(20, -14), [red, deep], SKShaderTileMode.Clamp);
                    f.Shader = g; c.DrawPath(hat, f); f.Shader = null; f.Color = white;
                }
                Ball(28, -19 + wave, 5.4f, 5.4f, white, puff);
                foreach (float x in new[] { -16f, -9, -2, 5, 12, 17 }) Ball(x, -16 - (1 - x * x / 324) * 3, 5.4f, 5, white, puff);
                break;
            }
        }
    }
}
