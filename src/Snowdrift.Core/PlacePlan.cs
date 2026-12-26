namespace Snowdrift.Core;

public readonly record struct Box(int X, int Y, int W, int H)
{
    public int Right => X + W;
    public int Bottom => Y + H;
    public bool Empty => W <= 0 || H <= 0;
    public static Box Edges(int l, int t, int r, int b) => new(l, t, r - l, b - t);
    public Box Cut(Box o)
    {
        int l = Math.Max(X, o.X), t = Math.Max(Y, o.Y), r = Math.Min(Right, o.Right), b = Math.Min(Bottom, o.Bottom);
        return r > l && b > t ? Edges(l, t, r, b) : default;
    }
    public bool Covers(Box o) => X <= o.X && Y <= o.Y && Right >= o.Right && Bottom >= o.Bottom;
    public bool Has(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;
}

/// <summary>
/// Decides, for one screen, which see-through windows are needed and which parts stay clear.
/// Bottom = just above the wallpaper, behind every program. Top = above everything.
/// All boxes are in desktop pixels.
/// </summary>
public sealed record PlacePlan(Box? Bottom, Box? Top, IReadOnlyList<Box> TopClear)
{
    public static readonly PlacePlan Nothing = new(null, null, []);

    /// <param name="programs">Visible program windows. Only needed when snow is on programs but not on the wallpaper,
    /// and to skip wallpaper snow nobody can see.</param>
    public static PlacePlan For(SnowSettings s, Box screen, Box taskbar, IReadOnlyList<Box> programs, bool fullScreenApp, bool decorated = false)
    {
        var plan = Falling(s, screen, taskbar, programs, fullScreenApp);
        if (!decorated || fullScreenApp || plan.Top == screen) return plan;
        // Lights and characters need the front window even where nothing falls in front of the programs.
        return new(plan.Bottom, screen, Uncovered(screen, plan.Top is { } t ? [t] : []));
    }

    /// <summary>The visible taskbar. An auto-hidden one leaves a sliver on the edge; that isn't a taskbar to snow on.</summary>
    public static Box Shown(Box taskbar, Box screen)
    {
        taskbar = taskbar.Cut(screen);
        return Math.Min(taskbar.W, taskbar.H) < 8 ? default : taskbar;
    }

    static PlacePlan Falling(SnowSettings s, Box screen, Box taskbar, IReadOnlyList<Box> programs, bool fullScreenApp)
    {
        taskbar = Shown(taskbar, screen);

        if (s.OnPrograms)
        {
            if (fullScreenApp && s.HideInFullScreen) return Nothing;
            var clear = new List<Box>();
            if (!s.OnWallpaper)
            {
                var keep = programs.Select(p => p.Cut(screen)).Where(p => !p.Empty).ToList();
                if (s.OnTaskbar && !taskbar.Empty) keep.Add(taskbar);
                clear = Uncovered(screen, keep);
                if (clear.Count == 1 && clear[0] == screen) return Nothing;
            }
            if (!s.OnTaskbar && !taskbar.Empty && !fullScreenApp) clear.Add(taskbar);
            return new(null, screen, clear);
        }

        if (fullScreenApp) return Nothing;
        Box? bottom = null;
        if (s.OnWallpaper)
        {
            bool seen = Uncovered(screen, [.. programs, taskbar]).Count > 0;
            if (seen) bottom = screen;
        }
        return new(bottom, s.OnTaskbar && !taskbar.Empty ? taskbar : null, []);
    }

    /// <summary>The parts of <paramref name="area"/> that none of the boxes cover, as boxes that don't overlap.</summary>
    public static List<Box> Uncovered(Box area, IReadOnlyList<Box> boxes)
    {
        var left = new List<Box> { area };
        foreach (var b in boxes)
        {
            var next = new List<Box>(left.Count + 3);
            foreach (var a in left)
            {
                var c = a.Cut(b);
                if (c.Empty) { next.Add(a); continue; }
                if (c.Y > a.Y) next.Add(Box.Edges(a.X, a.Y, a.Right, c.Y));
                if (c.Bottom < a.Bottom) next.Add(Box.Edges(a.X, c.Bottom, a.Right, a.Bottom));
                if (c.X > a.X) next.Add(Box.Edges(a.X, c.Y, c.X, c.Bottom));
                if (c.Right < a.Right) next.Add(Box.Edges(c.Right, c.Y, a.Right, c.Bottom));
            }
            left = next;
            if (left.Count == 0) break;
        }
        return left;
    }
}
