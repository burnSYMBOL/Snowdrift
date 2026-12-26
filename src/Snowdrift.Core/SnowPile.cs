namespace Snowdrift.Core;

/// <summary>Snow lying on an edge: one height per column, in pixels.</summary>
public sealed class SnowPile
{
    const float ColumnDips = 4;
    float[] _h = [];
    float _scale = 1;

    public float Tallest { get; private set; }
    float Column => ColumnDips * _scale;

    /// <param name="cap">Highest snow in pixels; 0 melts it all.</param>
    /// <param name="edges">Round off at both ends, as on top of a window.</param>
    public void Step(float dt, float width, float scale, float cap, bool edges)
    {
        _scale = scale;
        int n = Math.Max(2, (int)(width / Column) + 2);
        if (_h.Length != n) Array.Resize(ref _h, n);
        for (int i = 0; i < n; i++)
        {
            float h = _h[i];
            // Melts slowly, and quickly once it's turned off or over the limit.
            h -= dt * (cap > 0 ? .02f * scale : 40 * scale);
            // The limit rolls gently, so a full pile looks like drifts and not like a shelf.
            float at = i * ColumnDips, top = cap * (.72f + .17f * MathF.Sin(at * .011f + 1) + .11f * MathF.Sin(at * .027f));
            if (edges)
            {
                float d = Math.Min(i * Column, width - i * Column) / (26 * scale);
                top *= d <= 0 ? 0 : d >= 1 ? 1 : MathF.Sqrt(1 - (1 - d) * (1 - d));
            }
            if (h > top) h -= Math.Min(h - top, 30 * scale * dt);
            _h[i] = Math.Max(0, h);
        }
        // Wind and warmth smooth out small bumps.
        float even = Math.Min(.4f, dt * .8f), left = _h[0];
        for (int i = 1; i < n - 1; i++) { float was = _h[i]; _h[i] += ((left + _h[i + 1]) / 2 - was) * even; left = was; }
        // Steep edges slide down to the sides.
        float steep = (edges ? 3 : 1.6f) * scale, part = Math.Min(.45f, dt * 6), tallest = 0;
        for (int i = 1; i < n; i++)
        {
            float d = _h[i] - _h[i - 1];
            if (MathF.Abs(d) > steep)
            {
                float move = (MathF.Abs(d) - steep) * .5f * part * MathF.Sign(d);
                _h[i] -= move; _h[i - 1] += move;
            }
        }
        foreach (float h in _h) tallest = Math.Max(tallest, h);
        Tallest = tallest;
    }

    public float At(float x)
    {
        if (_h.Length < 2) return 0;
        float c = Math.Clamp(x / Column, 0, _h.Length - 1.001f);
        int i = (int)c;
        return _h[i] + (_h[i + 1] - _h[i]) * (c - i);
    }

    public void Land(float x, float size)
    {
        // Spread the flake as a soft bump about twice its width, so tiny and huge flakes both build smooth drifts.
        float reach = Math.Max(size, 9 * Column), lift = Math.Clamp(size * .16f, .5f * _scale, 5 * _scale);
        for (int i = Math.Max(0, (int)((x - reach) / Column)); i <= Math.Min(_h.Length - 1, (int)((x + reach) / Column)); i++)
        {
            float d = (i * Column - x) / reach;
            if (MathF.Abs(d) < 1) _h[i] += lift * (1 - d * d);
        }
    }

    /// <summary>Moving a window shakes some of its snow off.</summary>
    public void Shake(float pixels)
    {
        float keep = MathF.Exp(-pixels / (900 * _scale));
        for (int i = 0; i < _h.Length; i++) _h[i] *= keep;
    }

    /// <summary>Draws the snow between two x positions, with its bottom at <paramref name="floor"/>.</summary>
    public void Draw(Batch p, float left, float floor, float width, float from, float to, uint color, bool shaded)
    {
        if (Tallest < .3f) return;
        uint body = color & 0xFFFFFF | 0xF6000000, middle = shaded ? Mix(body, .10f) : body, low = shaded ? Mix(body, .27f) : body;
        float c = Column;
        int first = Math.Max(0, (int)((from - left) / c)), last = Math.Min(_h.Length - 2, (int)((Math.Min(to - left, width)) / c));
        for (int i = first; i <= last; i++)
        {
            float a = _h[i], b = _h[i + 1], x0 = left + i * c, x1 = left + Math.Min((i + 1) * c, width);
            if (a < .3f && b < .3f || x1 <= x0) continue;
            // A soft upper edge, bright snow, and cooler shade towards the bottom that follows the drift.
            p.Slope(x0, x1, floor - a - 1, floor - b - 1, floor - a, floor - b, body & 0xFFFFFF, body);
            p.Slope(x0, x1, floor - a, floor - b, floor - a * .5f, floor - b * .5f, body, middle);
            p.Slope(x0, x1, floor - a * .5f, floor - b * .5f, floor, floor, middle, low);
        }
    }

    static uint Mix(uint c, float t)
    {
        uint M(int s, float to) => (uint)((c >> s & 255) * (1 - t) + to * t) << s;
        return c & 0xFF000000 | M(16, 0x40) | M(8, 0x6A) | M(0, 0xA0);
    }
}
