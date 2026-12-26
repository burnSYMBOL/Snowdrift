using SkiaSharp;

namespace Snowdrift.Core;

/// <summary>What happens on program windows: settled snow, strings of lights, and visitors.</summary>
public sealed partial class SnowScene
{
    sealed class Ledge
    {
        public SceneWindow Window;
        public readonly SnowPile Pile = new();
        public bool Moved, Seen;
    }

    sealed class Visitor
    {
        public FlakeDesign Who;
        public nint On;
        public float At, Age, Life, Phase; // At: 0..1 along the window
        public bool Inside;
    }

    readonly Dictionary<nint, Ledge> _ledges = [];
    readonly List<Visitor> _visitors = [];
    IReadOnlyList<SceneWindow> _windows = [];
    SnowSettings? _lightsOf;
    uint[] _lights = [];
    float _nextVisit = 4;
    bool _summoned;
    FlakeDesign _lastWho;

    /// <summary>Where the free part of the screen starts: below a menu bar, or a taskbar at the top. Nothing on windows is drawn over that.</summary>
    public float Roof { get; set; }
    public int Visitors => _visitors.Count;
    public float TallestOnWindows => _ledges.Values.Select(l => l.Pile.Tallest).DefaultIfEmpty().Max();
    /// <summary>Asks for a visitor right now.</summary>
    public void Summon() => _summoned = true;

    Ledge? Find(nint id) => _ledges.GetValueOrDefault(id);

    /// <summary>Is this point in front of all solid windows that lie before the one at <paramref name="index"/>?</summary>
    bool Exposed(float x, float y, int index)
    {
        for (int i = 0; i < index; i++) if (_windows[i].Solid && _windows[i].Box.Has((int)x, (int)y)) return false;
        return true;
    }

    Ledge? LandingWindow(float x, float scale, float foot, float before)
    {
        for (int i = 0; i < _windows.Count; i++)
        {
            var w = _windows[i];
            // Windows against the top of the screen have no room for snow.
            if (!w.Decorate || w.Box.Y - Roof < 10 * scale || x < w.Box.X + 2 || x > w.Box.Right - 2 || Find(w.Id) is not { } l) continue;
            if (Hits(w.Box.Y - l.Pile.At(x - w.Box.X), foot, before, scale) && Exposed(x, w.Box.Y - 2, i)) return l;
        }
        return null;
    }

    void StepWindows(SnowSettings s, float dt, int width, int height, float scale, IReadOnlyList<SceneWindow> windows)
    {
        _windows = windows;
        foreach (var l in _ledges.Values) l.Seen = false;
        foreach (var w in windows)
        {
            if (!w.Decorate) continue;
            if (!_ledges.TryGetValue(w.Id, out var l)) _ledges[w.Id] = l = new() { Window = w };
            float moved = Math.Abs(w.Box.X - l.Window.Box.X) + Math.Abs(w.Box.Y - l.Window.Box.Y);
            l.Moved = moved > 25 * scale;
            if (moved > 0) l.Pile.Shake(moved);
            l.Window = w;
            l.Seen = true;
            bool room = w.Box.Y - Roof >= 10 * scale;
            l.Pile.Step(dt, w.Box.W, scale, s.SettleOnWindows && s.Effect == Effect.Snow && room ? Math.Min((float)s.PileHeight * scale, w.Box.Y - Roof) : 0, true);
        }
        foreach (var (id, l) in _ledges) if (!l.Seen) _ledges.Remove(id);

        // Visitors
        for (int i = _visitors.Count - 1; i >= 0; i--)
        {
            var v = _visitors[i];
            v.Age += dt;
            if (v.Age > v.Life || Find(v.On) == null || !s.Characters.Contains(v.Who)) _visitors.RemoveAt(i);
        }
        if (s.Characters.Count == 0) { _summoned = false; return; }
        _nextVisit -= dt;
        if (_nextVisit > 0 && !_summoned) return;
        if (_visitors.Count < 4 && Invite(s, width, height, scale))
        {
            _nextVisit = (s.CharacterOften switch { HowOften.Rarely => 90, HowOften.Often => 9, _ => 30 }) * (.6f + .8f * Luck());
            _summoned = false;
        }
        else { _nextVisit = 2; if (_visitors.Count >= 4) _summoned = false; }
    }

    bool Invite(SnowSettings s, int width, int height, float scale)
    {
        float size = (float)s.CharacterSize * scale;
        for (int attempt = 0; attempt < 24; attempt++)
        {
            int i = _rnd.Next(Math.Max(1, _windows.Count));
            if (i >= _windows.Count || !_windows[i].Decorate) continue;
            var w = _windows[i];
            if (w.Box.W < size * 2) continue;
            bool above = w.Box.Y - Roof >= size * .95f, below = w.Box.H > size * 2 && w.Box.Y > -4 * scale;
            bool inside = s.CharacterPlace switch { CharacterPlace.OnTop => false, CharacterPlace.Inside => true, _ => !above || Luck() < .3f };
            if (inside ? !below : !above) continue;
            // Inside, stay clear of the window's buttons on the right.
            float at = inside ? .1f + .6f * Luck() : .1f + .8f * Luck(), x = w.Box.X + at * w.Box.W;
            float mid = inside ? Math.Max(0, w.Box.Y) + size * .8f : w.Box.Y - size * .5f;
            if (x < size * .6f || x > width - size * .6f || mid > height) continue;
            if (!Exposed(x, mid, i) || !Exposed(x - size * .4f, mid, i) || !Exposed(x + size * .4f, mid, i)) continue;
            if (_visitors.Any(v => v.On == w.Id && Math.Abs(v.At - at) * w.Box.W < size * 1.1f)) continue;
            var choice = s.Characters.Count > 1 ? s.Characters.Where(c => c != _lastWho).ToList() : s.Characters;
            _lastWho = choice[_rnd.Next(choice.Count)];
            _visitors.Add(new() { Who = _lastWho, On = w.Id, At = at, Inside = inside, Life = 9 + 7 * Luck(), Phase = Luck() * 6 });
            return true;
        }
        return false;
    }

    void DrawWindows(Batch p, SnowSettings s, Box window, float ox, float oy, float scale, uint[] colors)
    {
        if (!ReferenceEquals(_lightsOf, s)) { _lightsOf = s; _lights = s.LightColors.Select(c => (uint)SKColor.Parse(c)).ToArray(); }
        float size = (float)s.CharacterSize * scale;
        for (int i = _windows.Count - 1; i >= 0; i--)
        {
            var w = _windows[i];
            if (!w.Decorate || Find(w.Id) is not { } ledge) continue;
            int m = (int)(size * 1.3f + 60 * scale + (float)(s.LightGap + (7 * s.LightDip + 13 * s.LightHeight) * s.LightSize) * scale);
            var area = Box.Edges(w.Box.X - m, w.Box.Y - m, w.Box.Right + m, w.Box.Y + (int)(size * 2) + m).Cut(new((int)ox, (int)oy, window.W, window.H));
            if (area.Empty) continue;
            // Windows in front hide what's on the ones behind.
            var front = new List<Box>();
            for (int j = 0; j < i; j++) if (_windows[j].Solid && !_windows[j].Box.Cut(area).Empty) front.Add(_windows[j].Box);
            foreach (var part in PlacePlan.Uncovered(area, front))
            {
                p.Clip(part.X - ox, part.Y - oy, part.W, part.H);
                foreach (var v in _visitors) if (v.On == w.Id) DrawVisitor(p, v, w.Box, part, ox, oy, size, scale);
                ledge.Pile.Draw(p, w.Box.X - ox, w.Box.Y - oy, w.Box.W, part.X - ox, part.Right - ox, PileColor(colors), true);
                foreach (var f in _flakes) if (f.Rest > 0 && f.On == w.Id) DrawFlake(p, s, f, window, ox, oy, scale, colors);
                if (s.Lights) DrawLights(p, s, w.Box, part, ox, oy, scale, _lights);
                p.EndClip();
            }
        }
    }

    void DrawVisitor(Batch p, Visitor v, Box w, Box part, float ox, float oy, float size, float scale)
    {
        // Pops up with a little bounce, stays, and ducks away again.
        float t = Math.Clamp(v.Age / .7f, 0, 1) - 1, up = 1 + 2.4f * t * t * t + 1.4f * t * t;
        float left = v.Life - v.Age;
        if (left < .5f) up = Math.Min(up, Math.Max(0, left / .5f));
        int wave = (int)(v.Age * 7) % FlakeArt.WaveFrames;
        // Wave for a while, then rest, then wave again.
        if ((v.Age + v.Phase) % 5 > 2.6f) wave = 0;
        bool blink = (v.Age + v.Phase) % 3.1f < .14f;
        var key = new SpriteKey(v.Who, 0xFFFFFFFF, false, SpriteKey.PixelsFor(size), (byte)(wave + (blink ? FlakeArt.WaveFrames : 0)));
        float x = w.X + v.At * w.W;
        if (!v.Inside)
        {
            // Behind the top edge of the window, as if standing at the back of it.
            var see = part.Cut(Box.Edges(part.X, part.Y, part.Right, w.Y));
            if (see.Empty) return;
            float bob = MathF.Sin(v.Age * 2.2f + v.Phase) * size * .012f;
            p.Clip(see.X - ox, see.Y - oy, see.W, see.H);
            p.Sprite(key, x - ox, w.Y - size * .44f + (1 - up) * size + bob - oy, size, size, MathF.Sin(v.Age * 1.7f + v.Phase) * .045f, 1);
            p.EndClip();
            return;
        }
        // Lowered from the top edge on a ribbon, swinging gently.
        float top = Math.Max(Roof, w.Y), rope = size * .34f, swing = MathF.Sin(v.Age * 1.5f + v.Phase) * .11f;
        float drop = (rope + size * .5f) * up - (1 - up) * size * .6f;
        var inner = part.Cut(Box.Edges(part.X, (int)top, part.Right, part.Bottom));
        if (inner.Empty) return;
        float cx = x + MathF.Sin(swing) * drop, cy = top + MathF.Cos(swing) * drop;
        p.Clip(inner.X - ox, inner.Y - oy, inner.W, inner.H);
        float hx = cx - MathF.Sin(swing) * size * .4f, hy = cy - MathF.Cos(swing) * size * .4f;
        p.Line(x - ox, top - oy, hx - ox, hy - oy, 2.6f * scale, 0xFFC62836);
        p.Line(x - .6f * scale - ox, top - oy, hx - .6f * scale - ox, hy - oy, .9f * scale, 0xB0FFFFFF);
        p.Sprite(key, cx - ox, cy - oy, size, size, -swing, 1);
        p.EndClip();
    }

    void DrawLights(Batch p, SnowSettings s, Box w, Box part, float ox, float oy, float scale, uint[] colors)
    {
        if (w.Y < -12 * scale) return; // its top edge is on the screen above
        float k = (float)s.LightSize * scale, sag = 7 * k * (float)s.LightDip, bulb = 13 * k, tall = bulb * (float)s.LightHeight;
        // Above the window when there's room, so the tips just touch it or keep the chosen gap; otherwise hanging down from its top edge.
        float need = sag + tall * .92f + 2 * k, room = w.Y - Roof - need - 3 * k;
        bool above = !s.LightsInside && room >= 0;
        float hook = (above ? w.Y - need - Math.Min((float)s.LightGap * scale, room) : Math.Max(Roof, w.Y) + (sag == 0 ? k : 0)) - oy;
        float inset = 6 * k, length = w.W - 2 * inset;
        if (length < 40 * k) return;
        int spans = Math.Max(1, (int)MathF.Round(length / (92 * k * (float)s.LightSpacing)));
        float span = length / spans;
        const int perSpan = 4, pieces = 6;
        float Y(float t) => hook + sag * 4 * t * (1 - t);
        for (int n = 0; n < spans; n++)
        {
            float x0 = w.X + inset + n * span;
            if (x0 > part.Right + 40 * k || x0 + span < part.X - 40 * k) continue;
            for (int j = 0; j < pieces; j++)
                p.Line(x0 + span * j / pieces - ox, Y(j / (float)pieces), x0 + span * (j + 1) / pieces - ox, Y((j + 1) / (float)pieces), 1.7f * k, 0xFF1F4A32);
            for (int j = 0; j < perSpan; j++)
            {
                int id = n * perSpan + j;
                float at = (j + .5f) / perSpan, x = x0 + span * at - ox, y = Y(at) + tall * .42f;
                uint color = colors[id % colors.Length];
                // All changes are slow fades, never flashes.
                float on = s.LightMode switch
                {
                    LightMode.Steady => 1,
                    LightMode.Alternate => Smooth(MathF.Sin((float)_time * 2.2f + (id % 2) * MathF.PI)),
                    LightMode.Chase => Smooth(MathF.Sin((float)_time * 3 - id * MathF.Tau / 6)),
                    _ => .25f + .75f * Smooth(MathF.Sin((float)_time * (.8f + .7f * (id * .618f % 1)) + id * 2.4f)),
                };
                float tilt = (at - .5f) * -.35f + MathF.Sin((float)_time * 1.1f + id) * .05f;
                int px = SpriteKey.PixelsFor(Math.Max(bulb, tall));
                if (s.LightGlow > 0) p.Sprite(new(FlakeDesign.Glow, color, false, 128), x, y + tall * .15f, bulb * 4.6f, (bulb + tall) * 2.3f, 0, on * (float)s.LightGlow);
                p.Sprite(new(FlakeDesign.Bulb, color, false, px, 0), x, y, bulb, tall, tilt, 1);
                if (on > .02f) p.Sprite(new(FlakeDesign.Bulb, color, false, px, 1), x, y, bulb, tall, tilt, on);
            }
        }
    }

    static float Smooth(float sine) { float t = Math.Clamp(.5f + sine * .75f, 0, 1); return t * t * (3 - 2 * t); }
}
