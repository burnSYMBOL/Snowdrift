using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using SkiaSharp;
using Snowdrift.Core;

namespace Snowdrift;

/// <summary>Small building blocks for the settings window.</summary>
static class Ui
{
    public static readonly Color Night = Color.Parse("#0F1829");
    public static readonly IBrush CardBrush = Brush.Parse("#C81A2740"), Edge = Brush.Parse("#2B3B5A"), Quiet = Brush.Parse("#A9B9D3"), Picked = Brush.Parse("#1BA0DD");

    public static TextBlock Text(string t, double size = 14, bool bold = false, IBrush? color = null) => new()
    {
        Text = t, FontSize = size, FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
        Foreground = color ?? Brushes.White, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
    };

    public static Border Card(string? title, params Control[] rows)
    {
        var p = new StackPanel { Spacing = 14 };
        if (title != null) p.Children.Add(Text(title, 16, true));
        p.Children.AddRange(rows);
        return new Border { Background = CardBrush, CornerRadius = new(12), Padding = new(20, 16), Child = p };
    }

    static Avalonia.Media.Imaging.Bitmap? _flame;
    public static Image Flame(double size)
    {
        var i = new Image { Source = _flame ??= new(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Snowdrift/burnsymbol.png"))), Width = size, Height = size };
        RenderOptions.SetBitmapInterpolationMode(i, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
        return i;
    }

    /// <summary>The flame and burnSYMBOL.com, written as on the site. A click opens it.</summary>
    public static Button Brand(double size)
    {
        var name = new TextBlock { FontSize = size, VerticalAlignment = VerticalAlignment.Center };
        name.Inlines!.AddRange([
            new Avalonia.Controls.Documents.Run("burn") { FontWeight = FontWeight.Bold, Foreground = Picked },
            new Avalonia.Controls.Documents.Run("SYMBOL") { FontWeight = FontWeight.Bold, Foreground = Brush.Parse("#E0E8F0") },
            new Avalonia.Controls.Documents.Run(".com") { Foreground = Quiet }]);
        var b = new Button
        {
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = size * .3, Children = { Flame(size * 1.7), name } },
            Background = Brushes.Transparent, MinHeight = 40, Padding = new(10, 0), CornerRadius = new(8), HorizontalAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center, Cursor = new(Avalonia.Input.StandardCursorType.Hand),
        };
        Avalonia.Automation.AutomationProperties.SetName(b, "Open burnsymbol.com");
        ToolTip.SetTip(b, "Open burnsymbol.com");
        b.Click += async (_, _) =>
        {
            try { if (TopLevel.GetTopLevel(b) is { } t) await t.Launcher.LaunchUriAsync(new Uri("https://burnsymbol.com")); }
            catch (Exception e) { Log.Write("Opening the site: " + e.Message); }
        };
        return b;
    }

    public static Control Page(params Control[] cards)
    {
        var p = new StackPanel { Spacing = 14, Margin = new(12, 16, 24, 20) };
        p.Children.AddRange(cards);
        p.Children.Add(Brand(15));
        return new ScrollViewer { Content = p };
    }

    public static (Control Row, Action<double> Set) Slider(string label, double min, double max, double value, Func<double, string> show, Action<double> changed, bool curved = false)
    {
        // Curved sliders give small values more room, where a little change matters most.
        double To(double v) => curved ? Math.Sqrt((v - min) / (max - min)) : (v - min) / (max - min);
        double From(double k) => min + (max - min) * (curved ? k * k : k);
        var text = Text(show(value), 14, false, Quiet);
        text.HorizontalAlignment = HorizontalAlignment.Right;
        bool setting = false;
        var s = new Slider { Minimum = 0, Maximum = 1, SmallChange = .01, LargeChange = .1, Value = To(value), MinHeight = 40 };
        AutomationProperties.SetName(s, label);
        s.PropertyChanged += (_, e) =>
        {
            if (e.Property != RangeBase.ValueProperty) return;
            text.Text = show(From(s.Value));
            if (!setting) changed(From(s.Value));
        };
        var g = new Grid { ColumnDefinitions = new("150,*,110") };
        g.Children.Add(Text(label));
        Grid.SetColumn(s, 1); g.Children.Add(s);
        Grid.SetColumn(text, 2); g.Children.Add(text);
        return (g, v => { setting = true; s.Value = To(Math.Clamp(v, min, max)); setting = false; });
    }

    public static (Control Row, ToggleSwitch Switch) Switch(string label, string? hint, bool value, Action<bool> changed)
    {
        var t = new ToggleSwitch { IsChecked = value, OnContent = "", OffContent = "", MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(t, label);
        t.IsCheckedChanged += (_, _) => changed(t.IsChecked == true);
        var words = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { Text(label) } };
        if (hint != null) words.Children.Add(Text(hint, 12.5, false, Quiet));
        var g = new Grid { ColumnDefinitions = new("*,Auto"), Children = { words } };
        Grid.SetColumn(t, 1); g.Children.Add(t);
        return (g, t);
    }

    /// <summary>A tile you can switch on and off, with a clear border when it's on.</summary>
    public static ToggleButton Tile(Control content, string name, bool on, double w, double h)
    {
        var t = new ToggleButton
        {
            Content = content, IsChecked = on, Width = w, Height = h, Padding = new(4), CornerRadius = new(10), BorderThickness = new(2),
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, Margin = new(0, 0, 10, 10),
        };
        foreach (var state in new[] { "", "Checked" })
            foreach (var over in new[] { "", "PointerOver", "Pressed" })
            {
                bool c = state != "";
                t.Resources["ToggleButtonBackground" + state + over] = Brush.Parse(c ? "#24477A" : over != "" ? "#26375A" : "#131E33");
                t.Resources["ToggleButtonBorderBrush" + state + over] = c ? Picked : Edge;
                t.Resources["ToggleButtonForeground" + state + over] = Brushes.White;
            }
        AutomationProperties.SetName(t, name);
        ToolTip.SetTip(t, name);
        return t;
    }

    public static Image Picture(FlakeDesign d, double size, SKBitmap? custom = null, uint color = 0xFFFFFFFF)
    {
        using var b = FlakeArt.Render(new(d, color, false, d is FlakeDesign.Snowman or FlakeDesign.Reindeer or FlakeDesign.Santa ? 256 : 128, d == FlakeDesign.Bulb ? (byte)1 : (byte)0), custom);
        return new Image { Source = ToAvalonia(b), Width = size, Height = size };
    }

    public static Bitmap ToAvalonia(SKBitmap b) =>
        new(PixelFormat.Bgra8888, AlphaFormat.Premul, b.GetPixels(), new PixelSize(b.Width, b.Height), new Vector(96, 96), b.RowBytes);
}

/// <summary>A small winter night with the user's own snow, so changes show at once.</summary>
sealed class Preview : Control
{
    readonly SnowScene _scene = new(7);
    readonly Atlas _atlas = new();
    readonly SkiaPainter _painter;
    readonly DispatcherTimer _timer;
    WriteableBitmap? _bitmap;
    SnowSettings _settings;
    long _last = Environment.TickCount64;
    public bool Paused;
    SceneWindow[] _windows = [];
    bool _summon;
    public void Summon() => _summon = true;

    public Preview(SnowSettings s)
    {
        _painter = new(_atlas);
        _settings = s.Copy();
        ClipToBounds = true;
        _timer = new(TimeSpan.FromMilliseconds(40), DispatcherPriority.Background, (_, _) => Tick());
    }

    public void Use(SnowSettings s) => _settings = s.Copy();
    public void Run(bool on) { if (on) { _last = Environment.TickCount64; _timer.Start(); } else _timer.Stop(); }

    void Tick()
    {
        long now = Environment.TickCount64;
        float dt = (now - _last) / 1000f;
        _last = now;
        double scale = Math.Min(1.5, TopLevel.GetTopLevel(this)?.RenderScaling ?? 1); // sharp enough for a strip, and much less work
        int w = (int)(Bounds.Width * scale), h = (int)(Bounds.Height * scale);
        if (w < 2 || h < 2 || Paused) return;
        // Busy only while you're looking at it.
        _timer.Interval = TimeSpan.FromMilliseconds((TopLevel.GetTopLevel(this) as Window)?.IsActive == false ? 250 : 50);
        if (_bitmap == null || _bitmap.PixelSize != new PixelSize(w, h))
        {
            _bitmap?.Dispose();
            _bitmap = new(new(w, h), new(96 * scale, 96 * scale), PixelFormat.Bgra8888, AlphaFormat.Premul);
        }
        _atlas.Use(_settings);
        // The strip is much smaller than a screen, so it gets extra flakes to give the right idea.
        var s = _settings.Copy();
        s.Amount = Math.Min(6000, (int)(s.Amount * 1.6));
        s.PileHeight = Math.Min(s.PileHeight, 16);
        s.CharacterSize = Math.Min(s.CharacterSize, 62);
        float k = (float)scale;
        // Two little windows show what happens on windows, when anything does.
        _windows = !s.Decorates || h < 120 * k ? [] :
        [
            new(1, new((int)(w - 300 * k), (int)(h - 74 * k), (int)(268 * k), (int)(120 * k)), true, true),
            new(2, new((int)(w - 520 * k), (int)(h - 52 * k), (int)(280 * k), (int)(100 * k)), true, true),
        ];
        if (_summon) { _summon = false; _scene.Summon(); }
        _scene.Step(s, dt, w, h, k, h, null, _windows);
        using (var fb = _bitmap.Lock())
        using (var surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul), fb.Address, fb.RowBytes))
        {
            surface.Canvas.DrawBitmap(Backdrop(w, h), 0, 0);
            for (int i = _windows.Length - 1; i >= 0; i--) LittleWindow(surface.Canvas, _windows[i].Box, k);
            var box = new Box(0, 0, w, h);
            _painter.Draw(surface.Canvas, b => _scene.Draw(b, s, box, box, (float)scale, h, [], SnowScene.ColorsOf(s), true));
        }
        InvalidateVisual();
    }

    SKBitmap? _backdrop;
    /// <summary>The hills never change, so they're drawn once.</summary>
    SKBitmap Backdrop(int w, int h)
    {
        if (_backdrop is { } b && b.Width == w && b.Height == h) return b;
        _backdrop?.Dispose();
        _backdrop = new(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var c = new SKCanvas(_backdrop);
        Scenery(c, w, h);
        return _backdrop;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer.Stop();
        _bitmap?.Dispose(); _bitmap = null; _backdrop?.Dispose(); _backdrop = null; _painter.Dispose(); _atlas.Dispose();
    }

    static void LittleWindow(SKCanvas c, Box b, float k)
    {
        using var p = new SKPaint { IsAntialias = true, Color = new(232, 239, 250) };
        c.DrawRoundRect(b.X, b.Y, b.W, b.H, 7 * k, 7 * k, p);
        p.Color = new(204, 217, 237); c.DrawRect(b.X, b.Y + 21 * k, b.W, k, p);
        p.Color = new(96, 116, 150); p.StrokeWidth = 1.2f * k; p.Style = SKPaintStyle.Stroke;
        float y = b.Y + 11 * k, x = b.Right - 14 * k, r = 3.2f * k;
        c.DrawLine(x - r, y - r, x + r, y + r, p); c.DrawLine(x + r, y - r, x - r, y + r, p);
        c.DrawRect(x - 18 * k - r, y - r, 2 * r, 2 * r, p); c.DrawLine(x - 36 * k - r, y, x - 36 * k + r, y, p);
    }

    static void Scenery(SKCanvas c, int w, int h)
    {
        using var p = new SKPaint { IsAntialias = true };
        using (var sky = SKShader.CreateLinearGradient(new(0, 0), new(0, h), [new(16, 28, 62), new(42, 74, 128), new(104, 142, 190)], [0, .6f, 1], SKShaderTileMode.Clamp))
        {
            p.Shader = sky; c.DrawRect(0, 0, w, h, p); p.Shader = null;
        }
        void Hills(float y, float height, float waves, float shift, SKColor color, bool trees)
        {
            float Y(float x) => h * (y - height * MathF.Sin(x / w * waves + shift) - height * .4f * MathF.Sin(x / w * waves * 2.3f + shift * 2));
            using var path = new SKPath();
            path.MoveTo(0, h);
            for (int x = 0; x <= w + 8; x += 8) path.LineTo(x, Y(x));
            path.LineTo(w, h); path.Close();
            p.Color = color; c.DrawPath(path, p);
            if (!trees) return;
            for (int i = 0; i < 26; i++)
            {
                float x = (i * 0.0391f + .013f * (i * 7 % 5)) * w, t = h * (.13f + .02f * (i * 5 % 7)), b = Y(x) + 3;
                using var tree = new SKPath();
                for (int k = 0; k < 3; k++)
                {
                    float top = b - t + k * t * .24f, half = t * (.13f + .07f * k);
                    tree.MoveTo(x, top); tree.LineTo(x + half, top + t * .42f); tree.LineTo(x - half, top + t * .42f); tree.Close();
                }
                c.DrawPath(tree, p);
            }
        }
        Hills(.74f, .08f, 7, .6f, new(58, 88, 138), false);
        Hills(.86f, .05f, 5, 2.2f, new(28, 48, 86), true);
        Hills(.95f, .03f, 6, 4, new(196, 214, 236), false);
    }

    public override void Render(DrawingContext c) { if (_bitmap != null) c.DrawImage(_bitmap, new Rect(Bounds.Size)); }
}

/// <summary>A little screen that shows which parts get snow.</summary>
sealed class PlacePicture(bool wallpaper, bool programs, bool taskbar) : Control
{
    public override void Render(DrawingContext c)
    {
        double w = Bounds.Width, h = Bounds.Height;
        IBrush off = Brush.Parse("#33425F"), on = Brush.Parse("#3F8AD0"), line = Brush.Parse("#7F93B5");
        c.DrawRectangle(wallpaper ? on : off, new Pen(line, 1.5), new Rect(1, 1, w - 2, h - 2), 5, 5);
        var win = new Rect(w * .28, h * .16, w * .46, h * .48);
        c.DrawRectangle(programs ? on : Brush.Parse("#1B2742"), new Pen(line, 1.5), win, 3, 3);
        c.DrawLine(new Pen(line, 1.5), new(win.X, win.Y + 8), new(win.Right, win.Y + 8));
        c.DrawRectangle(taskbar ? on : Brush.Parse("#1B2742"), new Pen(line, 1.5), new Rect(1, h - 15, w - 2, 14), 4, 4);
        var bar = new Rect(1, h - 15, w - 2, 14);
        for (int i = 0; i < 34; i++)
        {
            var p = new Point(w * ((i * .7549 + .07) % 1), h * ((i * .5698 + .05) % 1));
            bool show = bar.Contains(p) ? taskbar : win.Contains(p) ? programs : wallpaper;
            if (show && p.X > 5 && p.X < w - 5 && p.Y > 5 && p.Y < h - 4) c.DrawEllipse(Brushes.White, null, p, 1.8, 1.8);
        }
    }
}
