using SkiaSharp;

namespace Snowdrift.Core;

/// <summary>A program window on this screen, in pixels from the screen's top left corner.</summary>
/// <param name="Decorate">A real program window: it gets lights, snow and visitors.</param>
/// <param name="Solid">It hides what's behind it.</param>
public readonly record struct SceneWindow(nint Id, Box Box, bool Decorate, bool Solid);

/// <summary>Everything that falls on one screen, and what happens on its windows.</summary>
public sealed partial class SnowScene
{
    struct Flake
    {
        public float X, Y, Vx, Vy, Turn, Phase, Age;
        public float SizePick, DesignPick, ColorPick, SpeedPick, SwayPick, SpinPick; // fixed luck, 0..1
        public bool Settles;
        public float Fade; // 0..1: fades in when it appears mid-screen and out when there are too many
        public float Rest; // seconds a leaf stays lying on something
        public nint On;    // the window it lies on; 0 is the ground
        public float OnX;
    }

    readonly List<Flake> _flakes = [];
    readonly List<int> _order = []; // far to near; flakes keep their distance, so this rarely changes
    readonly Random _rnd;
    readonly SnowPile _ground = new();
    double _time;
    Effect _effect;

    public SnowScene(int seed = 0) => _rnd = seed == 0 ? new Random() : new Random(seed);

    public int Count => _flakes.Count;
    public float TallestPile => _ground.Tallest;
    float Luck() => (float)_rnd.NextDouble();

    /// <param name="scale">Windows display scale (1.5 = 150%), so snow looks the same size on every screen.</param>
    /// <param name="floor">Where snow lands when it piles up, usually the top of the taskbar.</param>
    /// <param name="windows">Program windows, front to back. Null when nothing happens on windows.</param>
    public void Step(SnowSettings s, float dt, int width, int height, float scale, float floor, (float X, float Y)? mouse, IReadOnlyList<SceneWindow>? windows = null)
    {
        dt = Math.Clamp(dt, 0, 0.1f);
        _time += dt;
        if (_effect != s.Effect) { _effect = s.Effect; _flakes.Clear(); }
        int want = (int)Math.Round(s.Amount * (width / scale) * (height / scale) / (1920.0 * 1080));
        if (s.Amount > 0) want = Math.Max(want, 1);
        int had = _flakes.Count;
        while (_flakes.Count < want) _flakes.Add(New(width, height));

        bool snow = s.Effect == Effect.Snow, leaves = s.Effect == Effect.Leaves, flies = s.Effect == Effect.Fireflies, rain = s.Effect == Effect.Rain;
        _ground.Step(dt, width, scale, s.PileUp && snow ? (float)s.PileHeight * scale : 0, false);
        StepWindows(s, dt, width, height, scale, windows ?? []);

        float gust = s.Gusts ? (float)(Math.Sin(_time * .37) * .6 + Math.Sin(_time * .91 + 2) * .4) * 160 : 0;
        float wind = ((float)s.Wind + gust) * scale;
        int resting = 0, before0 = _flakes.Count;
        float now = (float)(_time % 10000);
        foreach (var f in _flakes) if (f.Rest > 0) resting++;
        for (int i = _flakes.Count - 1; i >= 0; i--)
        {
            var f = _flakes[i];
            f.Age += dt;
            f.Fade = Math.Clamp(f.Fade + (i < want ? dt : -dt) * 1.6f, 0, 1);
            if (f.Fade <= 0 && i >= want) { _flakes.RemoveAt(i); continue; }
            float pick = Nearness(s, f), size = SizeOf(s, f) * scale, r = size / 2;

            if (f.Rest > 0)
            {
                f.Rest -= dt;
                if (f.On == 0) f.Y = floor - r * .35f;
                else if (Find(f.On) is { } w && !w.Moved && f.OnX < w.Window.Box.W) { f.X = w.Window.Box.X + f.OnX; f.Y = w.Window.Box.Y - r * .35f; }
                else { f.Rest = 0; f.Settles = false; } // the window went away or was dragged: fall on
                if (f.Rest <= 0 && f.Settles) f = Again(f, width, r, scale);
                _flakes[i] = f;
                continue;
            }

            // Bigger flakes look closer, so they fall faster and drift further.
            float near = s.Realistic ? .28f + .72f * pick : .55f + .45f * pick;
            if (flies)
            {
                // Wander in lazy loops instead of falling.
                float a = f.Phase + MathF.Sin(f.Age * (.35f + .5f * f.SwayPick) + f.Phase * 5) * 2.6f + f.Age * (f.SpinPick - .5f) * .5f;
                float v = (float)s.Speed * scale * (.35f + .5f * f.SpeedPick);
                f.Vx = MathF.Cos(a) * v + wind * .3f; f.Vy = MathF.Sin(a) * v * .7f;
            }
            else
            {
                float fall = (float)s.Speed * scale * near * (.8f + .4f * f.SpeedPick) * (rain ? 2.4f : 1);
                float swayRate = .5f + 1.1f * f.SwayPick;
                float sway = (float)s.Sway * 42 * scale * near * MathF.Cos(f.Age * swayRate + f.Phase) * swayRate;
                // Leaves glide: they slow down while sliding sideways.
                if (s.Realistic && snow)
                {
                    // Neighbors share the same air: slow eddies carry them together, and each still wobbles a little by itself.
                    var (ax, ay) = Air(f.X / scale, f.Y / scale, now);
                    float push = (.25f + .75f * (float)s.Sway) * near * scale;
                    sway = sway * .35f + ax * 34 * push;
                    fall += ay * 20 * push;
                }
                f.Vx = wind * near + sway * (leaves ? 1.9f : 1);
                f.Vy = fall * (leaves ? .6f + .55f * MathF.Pow(MathF.Sin(f.Age * swayRate + f.Phase), 2) : 1);
            }
            f.X += f.Vx * dt;
            f.Y += f.Vy * dt;
            f.Turn += (f.SpinPick - .5f) * 2 * (float)s.Spin * 3.2f * dt;

            if (s.AvoidMouse && mouse is { } m)
            {
                float dx = f.X - m.X, dy = f.Y - m.Y, reach = 130 * scale, d = MathF.Sqrt(dx * dx + dy * dy);
                if (d < reach && d > .01f)
                {
                    float push = (1 - d / reach) * 620 * scale * dt;
                    f.X += dx / d * push; f.Y += dy / d * push;
                }
            }

            if (f.X < -r) f.X = width + r - 1; else if (f.X > width + r) f.X = -r + 1;
            if (flies)
            {
                if (f.Y < -r) f.Y = height + r - 1; else if (f.Y > height + r) f.Y = -r + 1;
                _flakes[i] = f;
                continue;
            }

            bool landed = false;
            if (f.Settles && (snow || leaves && resting < want * .45f) && f.X >= 0 && f.X < width)
            {
                float foot = f.Y + r * .4f, before = foot - f.Vy * dt;
                // Only just reaching a surface counts: flakes that are already below it fall on.
                if (s.SettleOnWindows && LandingWindow(f.X, scale, foot, before) is { } w)
                {
                    if (snow) w.Pile.Land(f.X - w.Window.Box.X, size); else { f.On = w.Window.Id; f.OnX = f.X - w.Window.Box.X; }
                    landed = true;
                }
                else if (s.PileUp && Hits(floor - _ground.At(f.X), foot, before, scale))
                {
                    if (snow) _ground.Land(f.X, size); else f.On = 0;
                    landed = true;
                }
                if (landed && leaves) { f.Rest = 14 + 26 * Luck(); resting++; landed = false; }
            }
            if (landed || f.Y > height + r) f = Again(f, width, r, scale);
            _flakes[i] = f;
        }
        if (had != _flakes.Count || before0 != _flakes.Count || _order.Count != _flakes.Count)
        {
            _order.Clear();
            for (int i = 0; i < _flakes.Count; i++) _order.Add(i);
            _order.Sort((a, b) => _flakes[a].SizePick.CompareTo(_flakes[b].SizePick));
        }
    }

    static bool Hits(float top, float foot, float before, float scale) => foot >= top && before <= top + 2 * scale;

    /// <summary>How the air moves at a place, about -1..1: a few slow waves bent into each other, which look like eddies.</summary>
    static (float X, float Y) Air(float x, float y, float t)
    {
        float bend = MathF.Sin(x * .0041f + t * .23f) * 1.7f, a = y * .0067f + t * .41f + bend, b = x * .0093f - y * .0058f + t * .73f;
        return (.7f * MathF.Sin(a) + .3f * MathF.Sin(b), .6f * MathF.Cos(a * 1.3f + x * .003f) + .4f * MathF.Sin(b + 1.9f));
    }

    /// <summary>The same flake, starting over above the screen.</summary>
    Flake Again(in Flake old, int width, float r, float scale)
    {
        var n = New(width, 1);
        n.Y = -r - Luck() * 40 * scale;
        n.Fade = 1;
        n.SizePick = old.SizePick; // keeps the size, so r stays right
        return n;
    }

    Flake New(int width, int height) => new()
    {
        X = Luck() * width, Y = Luck() * height, Turn = Luck() * MathF.Tau, Phase = Luck() * MathF.Tau, Age = Luck() * 9,
        SizePick = MathF.Pow(Luck(), 1.7f), // more small ones than big ones, like real depth
        DesignPick = Luck(), ColorPick = Luck(), SpeedPick = Luck(), SwayPick = Luck(), SpinPick = Luck(), Settles = Luck() < .6f,
    };

    /// <summary>0 = far away, 1 = right in front. Realistic snow has many more far flakes.</summary>
    static float Nearness(SnowSettings s, in Flake f) => s.Realistic && s.Effect != Effect.Leaves ? MathF.Pow(f.SizePick, 1.25f) : f.SizePick;
    static float SizeOf(SnowSettings s, in Flake f) => (float)(s.MinSize + (s.MaxSize - s.MinSize) * Nearness(s, f));

    // ---- Drawing

    /// <summary>Draws the part of the screen a window shows. The painter's 0,0 is that window's corner.</summary>
    /// <param name="front">This is the window in front of the programs, so it also shows lights, snow and visitors on them.</param>
    public void Draw(Batch p, SnowSettings s, Box window, Box screen, float scale, float floor, IReadOnlyList<Box> clear, uint[] colors, bool front = false)
    {
        float ox = window.X - screen.X, oy = window.Y - screen.Y;
        if (!(clear.Count == 1 && clear[0] == window))
        {
            // Far to near, so close flakes pass in front of distant ones.
            foreach (int i in _order)
            {
                var f = _flakes[i];
                if (f.Rest <= 0 || f.On == 0) DrawFlake(p, s, f, window, ox, oy, scale, colors);
            }
            _ground.Draw(p, -ox, floor - oy, screen.W, 0, window.W, PileColor(colors), s.Realistic);
            p.Clear(clear, window.X, window.Y);
        }
        if (front) DrawWindows(p, s, window, ox, oy, scale, colors);
    }

    void DrawFlake(Batch p, SnowSettings s, in Flake f, Box window, float ox, float oy, float scale, uint[] colors)
    {
        float size = SizeOf(s, f) * scale, x = f.X - ox, y = f.Y - oy, r = size * .75f + 60 * scale;
        if (x < -r || y < -r || x > window.W + r || y > window.H + r) return;
        float pick = Nearness(s, f);
        var design = s.Designs[Math.Min((int)(f.DesignPick * s.Designs.Count), s.Designs.Count - 1)];
        uint color = colors[Math.Min((int)(f.ColorPick * colors.Length), colors.Length - 1)];
        float alpha = (float)s.Opacity * f.Fade;
        if (f.Rest > 0) alpha *= Math.Min(1, f.Rest);
        if (s.Twinkle) alpha *= .3f + .7f * (.5f + .5f * MathF.Sin(f.Age * (1.5f + 3 * f.SwayPick) + f.Phase * 3));

        if (s.Effect == Effect.Fireflies)
        {
            // Glow slowly up and down, each in its own time, with a dark pause between.
            float glow = Math.Max(0, MathF.Sin(f.Age * (.9f + .9f * f.SwayPick) + f.Phase));
            p.Sprite(new(design, color, false, SpriteKey.PixelsFor(size)), x, y, size, size, 0, alpha * (.06f + .94f * glow * glow));
            return;
        }
        if (s.Effect == Effect.Rain)
        {
            float speed = MathF.Sqrt(f.Vx * f.Vx + f.Vy * f.Vy);
            float length = size * (.5f + .5f * pick) + speed * (.012f + .03f * (float)s.MotionBlur), thick = Math.Max(1.4f * scale, size * .075f);
            p.Sprite(new(design, color, false, 64), x, y, thick, length, MathF.Atan2(-f.Vx, f.Vy), alpha * (.35f + .65f * pick));
            return;
        }

        bool leaf = s.Effect == Effect.Leaves, real = design == FlakeDesign.RealFlake;
        alpha *= !s.Realistic ? (leaf ? 1 : .65f + .35f * pick) : leaf ? .5f + .5f * pick : (.6f + .4f * MathF.Sqrt(pick)) * (.75f + .25f * f.SpeedPick);
        float turn = design is FlakeDesign.Heart or FlakeDesign.Custom ? MathF.Sin(f.Turn) * .5f : f.Turn; // these look wrong upside down
        float w = size, h = size;
        if (f.Rest > 0) h *= .55f; // lying flat
        else if (leaf || s.Realistic && !real)
        {
            // Tumbling: seen from the side it's narrow, and it catches the light when it faces you.
            float face = MathF.Abs(MathF.Cos(f.Age * (1 + 1.6f * f.SwayPick) + f.Phase));
            w *= leaf ? .3f + .7f * face : .5f + .5f * face;
            if (!leaf) alpha *= .72f + .28f * face;
        }
        byte blur = 0, frame = 0;
        if (real)
        {
            frame = (byte)(f.DesignPick * 97 % 1 * FlakeArt.RealFlakes);
            turn = MathF.Sin(f.Turn) * .4f; // keeps its light side up
            alpha *= .86f + .14f * MathF.Sin(f.Age * (2 + 3 * f.SpinPick) + f.Phase); // turning crystals catch the light
        }
        if (s.Realistic && size > 9 * scale) // smaller ones are soft already
        {
            // Sharp in the middle distance, soft right in front of you.
            blur = pick > .6f ? (byte)3 : pick > .36f ? (byte)1 : (byte)0;
            if (pick > .6f) alpha *= .85f;
        }
        var (sin, cos) = MathF.SinCos(turn);
        float ax = cos * w / 2, ay = sin * w / 2, bx = -sin * h / 2, by = cos * h / 2;
        if (s.Realistic && s.MotionBlur > 0 && f.Rest <= 0)
        {
            // Motion blur: the picture stretched along the way it travels while a camera's shutter is open, and fainter for it.
            float speed = MathF.Sqrt(f.Vx * f.Vx + f.Vy * f.Vy), smear = speed * (float)s.MotionBlur * .055f / size;
            if (smear > .02f)
            {
                smear = Math.Min(smear, 7);
                float dx = f.Vx / speed, dy = f.Vy / speed, along = (ax * dx + ay * dy) * smear, across = (bx * dx + by * dy) * smear;
                ax += dx * along; ay += dy * along; bx += dx * across; by += dy * across;
                alpha /= 1 + smear * .55f;
                if (size > 9 * scale) blur = Math.Max(blur, smear > .5f ? (byte)3 : smear > .15f ? (byte)1 : (byte)0);
            }
        }
        p.Sprite(new(design, color, s.Outline && !leaf, SpriteKey.PixelsFor(size), frame, blur, s.Realistic), x, y, ax, ay, bx, by, Math.Clamp(alpha, 0, 1));
    }

    /// <summary>Settled snow is mostly white, with a hint of the flakes' color.</summary>
    static uint PileColor(uint[] colors)
    {
        uint c = colors[0];
        uint M(int shift) => (uint)(255 - (255 - (c >> shift & 255)) * .35f) << shift;
        return 0xFF000000 | M(16) | M(8) | M(0);
    }

    public static uint[] ColorsOf(SnowSettings s) => s.Colors.Select(c => (uint)SKColor.Parse(c)).ToArray();
}
