using System.Runtime.InteropServices;
using SkiaSharp;

namespace Snowdrift.Core;

/// <summary>One corner of a four-cornered patch. U, V are pixels in the atlas; Color is ARGB, not premultiplied.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Vertex(float x, float y, float u, float v, uint color)
{
    public float X = x, Y = y, U = u, V = v;
    public uint Color = color;
    public const int Bytes = 20;
}

/// <summary>A run of patches that share a clip. Erase makes them wipe instead of draw.</summary>
public readonly record struct BatchPart(int FirstQuad, int Quads, Box? Clip, bool Erase);

/// <summary>
/// One picture that holds every flake, bulb and character, so a whole frame can be drawn from it in one go.
/// It keeps its width; when it fills up it gets taller, so places already given out stay right.
/// </summary>
public sealed class Atlas : IDisposable
{
    public const int Width = 2048, MaxHeight = 4096;
    readonly Dictionary<SpriteKey, Box> _spots = [];
    readonly Dictionary<int, (int X, int Y)> _shelves = [];
    int _nextShelf;
    bool _full;
    SKBitmap? _custom;
    string _look = "";

    public SKBitmap Pixels { get; private set; } = Blank(512);
    public int Height => Pixels.Height;
    /// <summary>Changes when everything must be sent to the graphics card again. Otherwise only new entries of <see cref="Placed"/>.</summary>
    public int Generation { get; private set; } = 1;
    public List<Box> Placed { get; } = [];
    public static readonly (float U, float V) White = (4, 4);
    /// <summary>A strip that's solid in the middle and fades at its long edges, for smooth lines.</summary>
    public static readonly Box Line = new(12, 2, 4, 8);

    public Atlas() => Reset();

    static SKBitmap Blank(int height)
    {
        var b = new SKBitmap(new SKImageInfo(Width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        b.Erase(SKColors.Transparent);
        return b;
    }

    void Reset()
    {
        _spots.Clear(); _shelves.Clear(); Placed.Clear();
        _full = false;
        Pixels.Erase(SKColors.Transparent);
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 20; x++)
                if (x < 9) Pixels.SetPixel(x, y, SKColors.White);
                else if (x > 10) Pixels.SetPixel(x, y, SKColors.White.WithAlpha((byte)(y is < 3 or > 8 ? 0 : y is 3 or 8 ? 150 : 255)));
        _nextShelf = 12;
        Generation++;
    }

    /// <summary>Forgets old pictures when colors, outline or the user's picture change.</summary>
    public void Use(SnowSettings s)
    {
        string look = string.Join(',', s.Colors) + s.Outline + "|" + s.CustomImage + "|" + string.Join(',', s.LightColors);
        if (look == _look && !_full) return;
        _look = look;
        _custom?.Dispose();
        _custom = LoadCustom(s.CustomImage);
        Reset();
    }

    public Box Find(SpriteKey key)
    {
        if (_spots.TryGetValue(key, out var spot)) return spot;
        var asked = key;
        while (!Room(key.Pixels, out spot))
        {
            _full = true; // tidied up the next time the settings change
            if (key.Pixels <= 4) return new((int)White.U, (int)White.V, 1, 1);
            key = key with { Pixels = key.Pixels / 2 }; // a smaller picture is better than none
        }
        using (var pic = FlakeArt.Render(key, _custom))
        using (var from = pic.PeekPixels())
            Copy(from, spot);
        Placed.Add(spot);
        return _spots[asked] = spot;
    }

    unsafe void Copy(SKPixmap from, Box to)
    {
        byte* src = (byte*)from.GetPixels(), dst = (byte*)Pixels.GetPixels();
        for (int y = 0; y < to.H; y++)
            new Span<byte>(src + y * from.RowBytes, to.W * 4).CopyTo(new(dst + (to.Y + y) * Pixels.RowBytes + to.X * 4, to.W * 4));
        Pixels.NotifyPixelsChanged();
    }

    bool Room(int n, out Box spot)
    {
        int step = n + 2; // a see-through gap, so neighbors never bleed in
        if (!_shelves.TryGetValue(n, out var at) || at.X + step > Width)
        {
            if (_nextShelf + step > Height && !Grow(_nextShelf + step)) { spot = default; return false; }
            at = (0, _nextShelf);
            _nextShelf += step;
        }
        spot = new(at.X + 1, at.Y + 1, n, n);
        _shelves[n] = (at.X + step, at.Y);
        return true;
    }

    unsafe bool Grow(int needed)
    {
        int h = Height;
        while (h < needed) h *= 2;
        if (h > MaxHeight) return false;
        var bigger = Blank(h);
        new Span<byte>((void*)Pixels.GetPixels(), Pixels.ByteCount).CopyTo(new((void*)bigger.GetPixels(), bigger.ByteCount));
        Pixels.Dispose();
        Pixels = bigger;
        Placed.Clear();
        Generation++;
        return true;
    }

    /// <summary>The user's picture, made at most 512 pixels big. Null when it's missing or not a picture.</summary>
    public static SKBitmap? LoadCustom(string? path)
    {
        if (path == null) return null;
        try
        {
            var b = SKBitmap.Decode(path);
            if (b == null || Math.Max(b.Width, b.Height) <= 512) return b;
            using (b)
            {
                float k = 512f / Math.Max(b.Width, b.Height);
                return b.Resize(new SKImageInfo(Math.Max(1, (int)(b.Width * k)), Math.Max(1, (int)(b.Height * k)), SKColorType.Bgra8888, SKAlphaType.Premul),
                    new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
            }
        }
        catch (Exception) { return null; }
    }

    public void Dispose() { Pixels.Dispose(); _custom?.Dispose(); }
}

/// <summary>Collects everything in one frame as patches of the atlas. Nothing is drawn until a painter takes the whole batch.</summary>
public sealed class Batch(Atlas atlas)
{
    public const int MaxQuads = 16384; // corners still count in 16 bits
    public readonly Atlas Atlas = atlas;
    public Vertex[] Vertices = new Vertex[4096];
    readonly List<BatchPart> _parts = [];
    readonly Stack<Box?> _clips = new();
    Box? _clip;
    int _start;

    public int Quads { get; private set; }
    public IReadOnlyList<BatchPart> Parts => _parts;

    public void Begin() { Quads = _start = 0; _clip = null; _clips.Clear(); _parts.Clear(); }
    public void End() => Close(false);

    void Close(bool erase)
    {
        if (Quads > _start) _parts.Add(new(_start, Quads - _start, _clip, erase));
        _start = Quads;
    }

    Span<Vertex> Next()
    {
        if (Quads >= MaxQuads) return default;
        int at = Quads++ * 4;
        if (at + 4 > Vertices.Length) Array.Resize(ref Vertices, Vertices.Length * 2);
        return Vertices.AsSpan(at, 4);
    }

    /// <summary>Draws a picture around x, y.</summary>
    public void Sprite(in SpriteKey key, float x, float y, float w, float h, float turn, float alpha)
    {
        var (sin, cos) = MathF.SinCos(turn);
        Sprite(key, x, y, cos * w / 2, sin * w / 2, -sin * h / 2, cos * h / 2, alpha);
    }

    /// <summary>The same, with the way from the middle to the right edge (ax, ay) and to the bottom edge (bx, by).</summary>
    public void Sprite(in SpriteKey key, float x, float y, float ax, float ay, float bx, float by, float alpha)
    {
        if (alpha < .004f) return;
        var s = Atlas.Find(key);
        var v = Next();
        if (v.IsEmpty) return;
        uint c = (uint)(Math.Min(alpha, 1) * 255) << 24 | 0xFFFFFF;
        v[0] = new(x - ax - bx, y - ay - by, s.X, s.Y, c);
        v[1] = new(x + ax - bx, y + ay - by, s.Right, s.Y, c);
        v[2] = new(x + ax + bx, y + ay + by, s.Right, s.Bottom, c);
        v[3] = new(x - ax + bx, y - ay + by, s.X, s.Bottom, c);
    }

    /// <summary>A strip with sloping top and bottom, and a color for each.</summary>
    public void Slope(float x0, float x1, float top0, float top1, float bottom0, float bottom1, uint top, uint bottom)
    {
        var v = Next();
        if (v.IsEmpty) return;
        var (u, w) = Atlas.White;
        // Any place in the white patch would do, but Skia skips pieces that use a single point of it.
        v[0] = new(x0, top0, u - 2, w - 2, top); v[1] = new(x1, top1, u + 2, w - 2, top);
        v[2] = new(x1, bottom1, u + 2, w + 2, bottom); v[3] = new(x0, bottom0, u - 2, w + 2, bottom);
    }

    public void Line(float x1, float y1, float x2, float y2, float width, uint argb)
    {
        float dx = x2 - x1, dy = y2 - y1, l = MathF.Sqrt(dx * dx + dy * dy);
        if (l < .01f) return;
        var v = Next();
        if (v.IsEmpty) return;
        var s = Atlas.Line;
        float k = (width + 1) / 2 / l * 1.15f, nx = -dy * k, ny = dx * k, u = s.X + 1, e = s.X + 3;
        v[0] = new(x1 + nx, y1 + ny, u, s.Y, argb); v[1] = new(x2 + nx, y2 + ny, e, s.Y, argb);
        v[2] = new(x2 - nx, y2 - ny, e, s.Bottom, argb); v[3] = new(x1 - nx, y1 - ny, u, s.Bottom, argb);
    }

    public void Clip(float x, float y, float w, float h)
    {
        Close(false);
        _clips.Push(_clip);
        var b = Box.Edges((int)MathF.Round(x), (int)MathF.Round(y), (int)MathF.Round(x + w), (int)MathF.Round(y + h));
        _clip = _clip is { } now ? now.Cut(b) : b;
    }

    public void EndClip() { Close(false); _clip = _clips.Pop(); }

    /// <summary>Makes areas fully see-through again.</summary>
    public void Clear(IReadOnlyList<Box> boxes, int dx, int dy)
    {
        if (boxes.Count == 0) return;
        Close(false);
        foreach (var b in boxes) Slope(b.X - dx, b.Right - dx, b.Y - dy, b.Y - dy, b.Bottom - dy, b.Bottom - dy, 0, 0);
        Close(true);
    }

    static ushort[]? _corners;
    /// <summary>Two triangles for every patch.</summary>
    public static ushort[] Corners
    {
        get
        {
            if (_corners != null) return _corners;
            var c = new ushort[MaxQuads * 6];
            for (int q = 0; q < MaxQuads; q++)
                for (int k = 0; k < 6; k++) c[q * 6 + k] = (ushort)(q * 4 + (k switch { 0 or 3 => 0, 1 => 1, 5 => 3, _ => 2 }));
            return _corners = c;
        }
    }
}

/// <summary>Draws a batch with Skia, without the graphics card: for the preview, the tests, and PCs where nothing else works.</summary>
public sealed class SkiaPainter(Atlas atlas) : IDisposable
{
    public readonly Batch Batch = new(atlas);
    readonly SKPaint _paint = new(), _wipe = new() { BlendMode = SKBlendMode.Clear };
    SKImage? _image;
    SKShader? _shader;
    int _generation, _placed;

    /// <summary>Collects a frame and draws it.</summary>
    public void Draw(SKCanvas canvas, Action<Batch> collect)
    {
        Batch.Begin();
        collect(Batch);
        Batch.End();
        Paint(canvas, Batch);
    }

    public void Paint(SKCanvas canvas, Batch batch)
    {
        if (_generation != atlas.Generation || _placed != atlas.Placed.Count)
        {
            _shader?.Dispose(); _image?.Dispose();
            _image = SKImage.FromPixels(atlas.Pixels.Info, atlas.Pixels.GetPixels(), atlas.Pixels.RowBytes); // looks at the atlas, no copy
            _shader = _image.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, new SKSamplingOptions(SKFilterMode.Linear));
            _paint.Shader = _shader;
            (_generation, _placed) = (atlas.Generation, atlas.Placed.Count);
        }
        foreach (var part in batch.Parts)
        {
            if (part.Clip is { } b) { canvas.Save(); canvas.ClipRect(SKRect.Create(b.X, b.Y, b.W, b.H)); }
            var from = batch.Vertices.AsSpan(part.FirstQuad * 4, part.Quads * 4);
            if (part.Erase)
                for (int i = 0; i < from.Length; i += 4) canvas.DrawRect(from[i].X, from[i].Y, from[i + 2].X - from[i].X, from[i + 2].Y - from[i].Y, _wipe);
            else
            {
                var at = new SKPoint[from.Length]; var uv = new SKPoint[from.Length]; var col = new SKColor[from.Length];
                for (int i = 0; i < from.Length; i++) { at[i] = new(from[i].X, from[i].Y); uv[i] = new(from[i].U, from[i].V); col[i] = new(from[i].Color); }
                using var v = SKVertices.CreateCopy(SKVertexMode.Triangles, at, uv, col, Core.Batch.Corners[..(part.Quads * 6)]);
                canvas.DrawVertices(v, SKBlendMode.Modulate, _paint);
            }
            if (part.Clip != null) canvas.Restore();
        }
    }

    public void Dispose() { _shader?.Dispose(); _image?.Dispose(); _paint.Dispose(); _wipe.Dispose(); }
}
