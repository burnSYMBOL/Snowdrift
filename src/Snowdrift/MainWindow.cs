using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Snowdrift.Core;
using static Snowdrift.Ui;
using Falls = Snowdrift.Core.Effect;

namespace Snowdrift;

sealed class MainWindow : Window
{
    readonly SnowSettings _s;
    readonly Preview _preview;
    readonly DispatcherTimer _save;
    readonly TextBlock _status = Text("Starting…", 13, false, Brushes.White);
    readonly Button _pause = new() { Content = "Pause snow", MinHeight = 40, VerticalContentAlignment = VerticalAlignment.Center, CornerRadius = new(8) };
    readonly TextBlock _weather = Text("", 13, false, Quiet);
    readonly List<Action> _show = []; // puts the settings back into the controls, after a preset
    internal readonly TabControl Tabs = new() { Padding = new(0) };
    bool _showing;
    WrapPanel _mine = null!;

    public event Action<SnowSettings>? Changed;
    public event Action? PauseClicked, QuitClicked, SummonClicked;

    public MainWindow(SnowSettings settings)
    {
        _s = settings;
        Title = "Snowdrift by burnSYMBOL.com";
        Width = 820; Height = 860; MinWidth = 660; MinHeight = 520;
        if (Screens.Primary is { Scaling: > 0 } screen) Height = Math.Clamp(screen.WorkingArea.Height / screen.Scaling - 48, MinHeight, 860); // fits small laptops, title bar included
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Night);
        _preview = new Preview(settings);
        _save = new(TimeSpan.FromMilliseconds(600), DispatcherPriority.Background, (_, _) => SaveNow());
        _save.Stop();

        _pause.Click += (_, _) => PauseClicked?.Invoke();
        var pill = new Border { Background = Brush.Parse("#B00F1829"), CornerRadius = new(8), Padding = new(12, 0), Height = 40, Child = _status };
        _pause.Background = Brush.Parse("#D0244A7D");
        var brand = Brand(20);
        brand.Background = Brush.Parse("#B00F1829"); brand.Margin = new(24, 16); brand.HorizontalAlignment = HorizontalAlignment.Right; brand.VerticalAlignment = VerticalAlignment.Top;
        var head = new Grid { Height = 170, Children = { _preview, brand, new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 10, Margin = new(24, 16), VerticalAlignment = VerticalAlignment.Top, Children = { _pause, pill },
        } } };

        var presets = new WrapPanel { Margin = new(24, 14, 24, 0) };
        presets.Children.Add(new Border { Margin = new(0, 0, 10, 8), Height = 40, Child = Text("Quick looks", 14, false, Quiet) });
        foreach (var p in Preset.All)
        {
            var b = new Button { Content = p.Name, MinHeight = 40, CornerRadius = new(20), Padding = new(12, 0), Margin = new(0, 0, 6, 8), VerticalContentAlignment = VerticalAlignment.Center };
            b.Click += (_, _) => { p.Apply(_s); Rebuild(); Apply(); };
            presets.Children.Add(b);
        }

        var mine = new WrapPanel { Margin = new(24, 0, 24, 0) };
        _mine = mine;
        ShowMine();

        foreach (var (name, _) in Pages) Tabs.Items.Add(new TabItem { Header = Text(name, 18, true) });
        Rebuild();
        Tabs.Margin = new(12, 4, 0, 0);

        var quit = new Button { Content = "Quit Snowdrift", MinHeight = 40, VerticalContentAlignment = VerticalAlignment.Center, CornerRadius = new(8) };
        quit.Click += (_, _) => QuitClicked?.Invoke();
        var foot = new Grid { ColumnDefinitions = new("*,Auto,Auto"), Margin = new(24, 10), Children = { Text("You can close this window: it keeps snowing. The snowflake " + Os.Tray + " brings it back.", 12.5, false, Quiet) } };
        var mark = Brand(14); mark.Margin = new(8, 0);
        Grid.SetColumn(mark, 1); Grid.SetColumn(quit, 2); foot.Children.AddRange([mark, quit]);

        var all = new DockPanel();
        DockPanel.SetDock(head, Dock.Top); DockPanel.SetDock(presets, Dock.Top); DockPanel.SetDock(mine, Dock.Top); DockPanel.SetDock(foot, Dock.Bottom);
        // The flame, faint, behind every page.
        var flame = Flame(420); flame.Opacity = .3; flame.IsHitTestVisible = false; flame.HorizontalAlignment = HorizontalAlignment.Right; flame.VerticalAlignment = VerticalAlignment.Bottom; flame.Margin = new(0, 0, -60, -40);
        all.Children.AddRange([head, presets, mine, foot, new Panel { ClipToBounds = true, Children = { flame, Tabs } }]);
        Content = all;

        Opened += (_, _) => _preview.Run(true);
        PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty || e.Property == WindowStateProperty) _preview.Run(IsVisible && WindowState != WindowState.Minimized); };
        Closing += (_, _) =>
        {
            SaveNow(); // the snow goes on without this window
        };
    }

    (string Name, Func<Control> Make)[] Pages => [("What falls", Flakes), ("Movement", Movement), ("Windows", OnWindows), ("Where", Where), ("Program", ProgramPage)];

    /// <summary>Makes all pages again from the settings, after a quick look or when something else should fall.</summary>
    void Rebuild()
    {
        _show.Clear();
        _screenCount = FindScreens?.Invoke().Count ?? 0;
        for (int i = 0; i < Pages.Length; i++)
        {
            var tab = (TabItem)Tabs.Items[i]!;
            double at = (tab.Content as ScrollViewer)?.Offset.Y ?? 0;
            var page = (ScrollViewer)Pages[i].Make();
            tab.Content = page;
            if (at > 0) Dispatcher.UIThread.Post(() => page.Offset = new(0, at), DispatcherPriority.Background);
        }
    }

    static Button Pill(string text, bool strong = false)
    {
        var b = new Button { Content = text, MinHeight = 40, CornerRadius = new(20), Padding = new(12, 0), Margin = new(0, 0, 6, 8), VerticalContentAlignment = VerticalAlignment.Center };
        if (strong) b.Background = Brush.Parse("#24477A");
        return b;
    }

    /// <summary>The user's own presets, and the way to save one.</summary>
    void ShowMine(string? removing = null, bool naming = false)
    {
        _mine.Children.Clear();
        _mine.Children.Add(new Border { Margin = new(0, 0, 10, 8), Height = 40, Child = Text("My presets", 14, false, Quiet) });
        foreach (var look in _s.MyLooks.ToList())
        {
            if (look.Name == removing)
            {
                var yes = Pill($"Delete “{look.Name}”", true); var no = Pill("Keep it");
                yes.Click += (_, _) => { _s.MyLooks.Remove(look); ShowMine(); SaveNow(); };
                no.Click += (_, _) => ShowMine();
                _mine.Children.AddRange([yes, no]);
                continue;
            }
            var use = new Button { Content = look.Name, MinHeight = 40, CornerRadius = new(20, 0, 0, 20), Padding = new(14, 0, 8, 0), Margin = new(0, 0, 1, 8), VerticalContentAlignment = VerticalAlignment.Center };
            use.Click += (_, _) => { _s.UseSaved(look); Rebuild(); Apply(); };
            var gone = new Button { Content = "✕", FontSize = 11, MinHeight = 40, MinWidth = 34, CornerRadius = new(0, 20, 20, 0), Padding = new(4, 0, 8, 0), Margin = new(0, 0, 6, 8), VerticalContentAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Center };
            AutomationProperties.SetName(gone, "Delete " + look.Name);
            ToolTip.SetTip(gone, "Delete this preset");
            gone.Click += (_, _) => ShowMine(removing: look.Name);
            _mine.Children.AddRange([use, gone]);
        }
        if (!naming)
        {
            var add = Pill("Save this look…");
            add.Click += (_, _) => ShowMine(naming: true);
            _mine.Children.Add(add);
            return;
        }
        var name = new TextBox { PlaceholderText = "Name for this preset", MaxLength = 40, Width = 220, MinHeight = 40, Margin = new(0, 0, 6, 8), VerticalContentAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(name, "Name for this preset");
        var save = Pill("Save", true); var cancel = Pill("Cancel");
        void Known() => save.Content = _s.MyLooks.Any(l => string.Equals(l.Name, name.Text?.Trim(), StringComparison.CurrentCultureIgnoreCase)) ? "Replace" : "Save";
        void Save() { if (string.IsNullOrWhiteSpace(name.Text)) { name.Focus(); return; } _s.SaveLook(name.Text); ShowMine(); SaveNow(); }
        name.TextChanged += (_, _) => Known();
        name.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) Save(); else if (e.Key == Avalonia.Input.Key.Escape) ShowMine(); };
        save.Click += (_, _) => Save();
        cancel.Click += (_, _) => ShowMine();
        _mine.Children.AddRange([name, save, cancel]);
        name.AttachedToVisualTree += (_, _) => name.Focus();
    }

    /// <summary>What's really falling now, which the weather may have changed.</summary>
    public void ShowNow(SnowSettings now, string weather)
    {
        _preview.Use(now);
        _weather.Text = weather;
    }

    public void ShowStatus(string text)
    {
        _status.Text = text;
        if (_screenCount != (FindScreens?.Invoke().Count ?? 0)) Rebuild(); // a screen was plugged in or found
    }
    int _screenCount;
    public void ShowPaused(bool paused) { _pause.Content = paused ? "Let it snow" : "Pause snow"; _preview.Paused = paused; }
    public void SaveNow() { _save.Stop(); Store.Save(_s); }

    void Apply()
    {
        if (_showing) return;
        _s.Clean();
        _preview.Use(_s);
        Changed?.Invoke(_s);
        _save.Stop(); _save.Start();
    }

    void ShowAll() { _showing = true; foreach (var a in _show) a(); _showing = false; }

    Control Slide(string label, double min, double max, Func<double> get, Action<double> set, Func<double, string> show, bool curved = false)
    {
        var (row, put) = Slider(label, min, max, get(), show, v => { if (_showing) return; set(v); Apply(); }, curved);
        _show.Add(() => put(get()));
        return row;
    }

    Control Toggle(string label, string? hint, Func<bool> get, Action<bool> set)
    {
        var (row, sw) = Switch(label, hint, get(), v => { if (_showing) return; set(v); Apply(); });
        _show.Add(() => sw.IsChecked = get());
        return row;
    }

    /// <summary>Lists the screens. Not set in the tests.</summary>
    public static Func<List<ScreenInfo>>? FindScreens;

    // ---- Where

    Control Where()
    {
        var result = Text("", 14, false, Quiet);
        void Describe() => result.Text = (_s.OnWallpaper, _s.OnPrograms, _s.OnTaskbar) switch
        {
            (true, true, true) => "It falls in front of everything on your screen. You can still click through it.",
            (true, true, false) => "It falls in front of everything except the " + Os.Bar + ".",
            (true, false, true) => "It falls on the wallpaper, behind your programs, and across the " + Os.Bar + ".",
            (true, false, false) => "It falls only on the wallpaper, behind all your programs.",
            (false, true, true) => "It falls on your programs and the " + Os.Bar + ", and the wallpaper stays clear.",
            (false, true, false) => "It falls only on your programs.",
            (false, false, true) => "It falls only across the " + Os.Bar + ".",
            _ => "Pick at least one place to see snow.",
        };
        var tiles = new WrapPanel();
        void Add(string name, string hint, PlacePicture picture, Func<bool> get, Action<bool> set)
        {
            picture.Width = 150; picture.Height = 88;
            var t = Tile(new StackPanel { Spacing = 8, Children = { picture, Centered(Text(name, 15, true)), Centered(Text(hint, 12.5, false, Quiet)) } }, name, get(), 220, 164);
            t.IsCheckedChanged += (_, _) => { set(t.IsChecked == true); Describe(); Apply(); };
            tiles.Children.Add(t);
        }
        Add("Wallpaper", "Desktop and its icons", new(true, false, false), () => _s.OnWallpaper, v => _s.OnWallpaper = v);
        Add("Programs", "On top of all windows", new(false, true, false), () => _s.OnPrograms, v => _s.OnPrograms = v);
        Add(Os.BarTitle, "Across the " + Os.Bar, new(false, false, true), () => _s.OnTaskbar, v => _s.OnTaskbar = v);
        Describe();

        var cards = new List<Control>
        {
            Card("Let it fall on", tiles, result, Text("Lights, settled snow and visitors on windows have their own switches under Windows.", 12.5, false, Quiet)),
            Card("When to hide it",
                Toggle("Hide during full-screen games and videos", "The snow comes back by itself afterwards.", () => _s.HideInFullScreen, v => _s.HideInFullScreen = v),
                Os.Windows ? Toggle("Leave snow out of screenshots and recordings", "You still see it; people watching your shared screen don't.", () => _s.HideFromCapture, v => _s.HideFromCapture = v) : new Panel()),
        };
        if (FindScreens is { } find)
        {
            var screens = find();
            if (screens.Count > 1)
                cards.Insert(1, Card("Screens", [.. screens.Select((i, n) => Toggle($"Screen {n + 1}{(i.Primary ? " (main)" : "")}", $"{i.Bounds.W} × {i.Bounds.H}",
                    () => !_s.SkippedScreens.Contains(i.Id), v => { _s.SkippedScreens.Remove(i.Id); if (!v) _s.SkippedScreens.Add(i.Id); }))]));
        }
        return Page([.. cards]);
    }

    static TextBlock Centered(TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center; return t; }

    // ---- What falls

    Control Flakes()
    {
        var cards = new List<Control> { WhatFalls() };
        if (_s.MatchWeather) cards.Add(WeatherCard());
        else cards.AddRange(LookCards());
        return Page([.. cards]);
    }

    Control WhatFalls()
    {
        var row = new WrapPanel();
        void Add(string name, Control picture, bool on, Action pick)
        {
            var t = Tile(new StackPanel { Spacing = 6, Children = { picture, Centered(Text(name, 13)) } }, name, on, 132, 100);
            t.IsCheckedChanged += (_, _) => { if (_showing) return; pick(); Rebuild(); Apply(); };
            row.Children.Add(t);
        }
        void AddEffect(string name, Falls e, FlakeDesign d, uint color) =>
            Add(name, d == FlakeDesign.Drop ? Rain() : Picture(d, 50, null, color), !_s.MatchWeather && _s.Effect == e, () => { _s.MatchWeather = false; _s.SwitchTo(e); });
        Control Rain()
        {
            var c = new Canvas { Width = 50, Height = 50, HorizontalAlignment = HorizontalAlignment.Center };
            foreach (var (x, y, h) in new[] { (6, 6, 26), (17, 20, 28), (27, 2, 30), (38, 16, 26), (46, 4, 20) })
            {
                var drop = Picture(FlakeDesign.Drop, 5, null, 0xFFCFE4F7);
                drop.Height = h; drop.Stretch = Stretch.Fill; drop.RenderTransform = new RotateTransform(12);
                Canvas.SetLeft(drop, x); Canvas.SetTop(drop, y); c.Children.Add(drop);
            }
            return c;
        }
        AddEffect("Snow", Falls.Snow, FlakeDesign.Fern, 0xFFFFFFFF);
        AddEffect("Autumn leaves", Falls.Leaves, FlakeDesign.Maple, 0xFFE86A2A);
        AddEffect("Fireflies", Falls.Fireflies, FlakeDesign.Firefly, 0xFFF0FF80);
        AddEffect("Rain", Falls.Rain, FlakeDesign.Drop, 0xFFCFE4F7);
        Add("Match my weather", new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
            Children = { Picture(FlakeDesign.Firefly, 50, null, 0xFFFFC94A), Picture(FlakeDesign.Crisp, 34) } }, _s.MatchWeather, () => _s.MatchWeather = true);
        return Card("Show", row, Text("Each one remembers its own look and movement.", 13, false, Quiet));
    }

    Control WeatherCard()
    {
        var town = new TextBox { PlaceholderText = "Your town", MinHeight = 40, Width = 260, VerticalContentAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(town, "Your town");
        var find = new Button { Content = "Find", MinHeight = 40, VerticalContentAlignment = VerticalAlignment.Center, CornerRadius = new(8) };
        var results = new StackPanel { Spacing = 6 };
        var place = Text(_s.PlaceName == "" ? "No town chosen yet, so the last effect keeps falling." : _s.PlaceName, 15, true);
        async void Look()
        {
            if (string.IsNullOrWhiteSpace(town.Text)) return;
            find.IsEnabled = false;
            results.Children.Clear();
            try
            {
                var found = await Weather.Find(town.Text);
                if (found.Count == 0) results.Children.Add(Text("No town with that name. Check the spelling, or try a bigger town nearby.", 13, false, Quiet));
                foreach (var p in found)
                {
                    var b = new Button { Content = p.Name, MinHeight = 40, VerticalContentAlignment = VerticalAlignment.Center, CornerRadius = new(8) };
                    b.Click += (_, _) => { (_s.PlaceName, _s.Latitude, _s.Longitude) = (p.Name, p.Latitude, p.Longitude); Rebuild(); Apply(); };
                    results.Children.Add(b);
                }
            }
            catch (Exception e) { Log.Write("Town search: " + e.Message); results.Children.Add(Text("The weather service can't be reached. Check your internet connection and try again.", 13, false, Quiet)); }
            find.IsEnabled = true;
        }
        find.Click += (_, _) => Look();
        town.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) Look(); };
        var dry = Choice("When it's dry", ["Nothing falls", "Follow the season", "Snow", "Autumn leaves", "Fireflies"], (int)_s.WhenDry, i => _s.WhenDry = (DryChoice)i);
        (_weather.Parent as Panel)?.Children.Remove(_weather);
        return Card("Match my weather", place, _weather,
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { town, find } }, results, dry,
            Text("Rain and snow follow the real weather, how heavy it is, and the wind. Following the season means leaves in autumn and fireflies on warm summer nights. To change how each one looks, pick it above.", 13, false, Quiet),
            Text("Weather from Open-Meteo.com. Only your town's name and position are sent, never your exact place.", 12.5, false, Quiet));
    }

    Control Choice(string label, string[] options, int now, Action<int> pick)
    {
        var box = new ComboBox { MinHeight = 40, MinWidth = 220, ItemsSource = options, SelectedIndex = now };
        AutomationProperties.SetName(box, label);
        box.SelectionChanged += (_, _) => { if (_showing || box.SelectedIndex < 0) return; pick(box.SelectedIndex); Apply(); };
        var g = new Grid { ColumnDefinitions = new("*,Auto"), Children = { Text(label) } };
        Grid.SetColumn(box, 1); g.Children.Add(box);
        return g;
    }

    IEnumerable<Control> LookCards()
    {
        bool isSnow = _s.Effect == Falls.Snow;
        var designs = new WrapPanel();
        var tiles = new Dictionary<FlakeDesign, ToggleButton>();
        void Pick(FlakeDesign d, ToggleButton t)
        {
            if (_showing) return;
            if (t.IsChecked == true) { if (!_s.Designs.Contains(d)) _s.Designs.Add(d); }
            else if (_s.Designs.Count > 1) _s.Designs.Remove(d);
            else { _showing = true; t.IsChecked = true; _showing = false; return; } // at least one stays on
            Apply();
        }
        foreach (var d in Look.DesignsFor(_s.Effect))
        {
            var t = Tile(new StackPanel { Spacing = 6, Children = { Picture(d, 52, null, isSnow ? 0xFFFFFFFF : (uint)SkiaSharp.SKColor.Parse(_s.Colors[0])), Centered(Text(FlakeArt.NameOf(d), 12.5)) } }, FlakeArt.NameOf(d), _s.Designs.Contains(d), 92, 96);
            t.IsCheckedChanged += (_, _) => Pick(d, t);
            tiles[d] = t; designs.Children.Add(t);
        }

        var ownHint = Text("", 12.5, false, Quiet);
        var ownTile = new ContentControl { VerticalAlignment = VerticalAlignment.Center };
        void ShowOwn(string? problem = null)
        {
            using var pic = Atlas.LoadCustom(_s.CustomImage);
            ownTile.Content = null;
            tiles.Remove(FlakeDesign.Custom);
            ownTile.IsVisible = pic != null;
            ownHint.Text = problem ?? (pic != null ? "Your picture falls with the other picked designs."
                : _s.CustomImage != null ? "Your picture can't be found any more. Choose it again." : "PNG with a see-through background works best.");
            if (pic == null) return;
            var t = Tile(Picture(FlakeDesign.Custom, 52, pic), "My picture", _s.Designs.Contains(FlakeDesign.Custom), 72, 72);
            t.Margin = new(0, 0, 14, 0);
            t.IsCheckedChanged += (_, _) => Pick(FlakeDesign.Custom, t);
            tiles[FlakeDesign.Custom] = t;
            ownTile.Content = t;
        }
        var choose = new Button { Content = "Choose picture…", MinHeight = 40, VerticalContentAlignment = VerticalAlignment.Center, CornerRadius = new(8), VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 14, 0) };
        choose.Click += async (_, _) =>
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Choose a picture for your snowflakes",
                FileTypeFilter = [new FilePickerFileType("Pictures") { Patterns = ["*.png", "*.webp", "*.gif", "*.jpg", "*.jpeg", "*.bmp"] }],
            });
            if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path) return;
            using (var test = Atlas.LoadCustom(path))
                if (test == null) { ShowOwn("That file isn't a picture Snowdrift can open. Try a PNG or JPG."); return; }
            _s.CustomImage = path;
            if (!_s.Designs.Contains(FlakeDesign.Custom)) _s.Designs.Add(FlakeDesign.Custom);
            ShowOwn(); Apply();
        };
        ShowOwn();
        ownHint.MaxWidth = 380;
        var own = new StackPanel { Orientation = Orientation.Horizontal, Children = { ownTile, choose, ownHint } };
        _show.Add(() => { foreach (var (d, t) in tiles) t.IsChecked = _s.Designs.Contains(d); });

        if (_s.Effect != Falls.Fireflies)
        {
            var blur = Slide("Motion blur", 0, 1, () => _s.MotionBlur, v => _s.MotionBlur = v, v => v < .02 ? "Off" : $"{v * 100:0}%");
            if (_s.Effect == Falls.Rain) yield return Card("Realistic", blur);
            else yield return Card("Realistic", Toggle("Realistic mode", "Near flakes are brighter and faster, far ones faint and slow. They drift together on the same air, and blur as they move.", () => _s.Realistic, v => _s.Realistic = v), blur);
        }
        if (isSnow) yield return Card("Design", Text("Pick as many as you like. They fall mixed together.", 13, false, Quiet), designs, own);
        else if (_s.Effect == Falls.Leaves) yield return Card("Leaves", Text("Pick as many as you like. They fall mixed together.", 13, false, Quiet), designs);
        yield return Card("Size",
                Slide("Smallest", 2, 200, () => _s.MinSize, v => { _s.MinSize = v; if (_s.MaxSize < v) { _s.MaxSize = v; ShowAll(); } }, v => $"{v:0} px", true),
                Slide("Largest", 2, 200, () => _s.MaxSize, v => { _s.MaxSize = v; if (_s.MinSize > v) { _s.MinSize = v; ShowAll(); } }, v => $"{v:0} px", true));
        yield return Colours();
        yield return Card("Finish",
                Slide("Visibility", .05, 1, () => _s.Opacity, v => _s.Opacity = v, v => $"{v * 100:0}%"),
                Toggle("Soft outline", "Keeps pale flakes visible on white windows.", () => _s.Outline, v => _s.Outline = v),
                Toggle("Twinkle", "They shimmer as they fall.", () => _s.Twinkle, v => _s.Twinkle = v));
    }

    Control Colours()
    {
        (string Name, string Hex)[] ready = [("White", "#FFFFFF"), ("Ice", "#CFEBFF"), ("Sky", "#6FC3FF"), ("Lilac", "#B79BFF"), ("Pink", "#FF7AA8"), ("Red", "#F0504F"),
            ("Gold", "#FFD66B"), ("Mint", "#7CE0A3"), ("Pine", "#2F9E63"), ("Silver", "#BCC6D4")];
        var row = new WrapPanel();
        void Fill()
        {
            row.Children.Clear();
            string Key(string c) => Color.TryParse(c, out var v) ? v.ToString() : c;
            var extra = _s.Colors.Where(c => ready.All(r => Key(r.Hex) != Key(c))).Select(c => (Name: "My color " + c, Hex: c));
            foreach (var (name, hex) in ready.Concat(extra))
            {
                var t = Tile(new Border { Width = 32, Height = 32, CornerRadius = new(16), Background = Brush.Parse(hex) }, name, _s.Colors.Any(c => Key(c) == Key(hex)), 52, 52);
                t.IsCheckedChanged += (_, _) =>
                {
                    if (_showing) return;
                    if (t.IsChecked == true) _s.Colors.Add(hex);
                    else if (_s.Colors.Count > 1) _s.Colors.RemoveAll(c => Key(c) == Key(hex));
                    else { _showing = true; t.IsChecked = true; _showing = false; return; }
                    Apply();
                };
                row.Children.Add(t);
            }
        }
        Fill();
        _show.Add(Fill);
        var picker = new ColorPicker { Color = Color.Parse("#9AD0FF"), IsAlphaEnabled = false, MinHeight = 40, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(picker, "Your own color");
        var add = new Button { Content = "Add this color", MinHeight = 40, VerticalContentAlignment = VerticalAlignment.Center, CornerRadius = new(8) };
        add.Click += (_, _) =>
        {
            var c = picker.Color;
            string hex = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
            if (!_s.Colors.Contains(hex)) _s.Colors.Add(hex);
            Fill(); Apply();
        };
        return Card("Color", Text("Pick one, or several for a mix.", 13, false, Quiet), row,
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { picker, add } });
    }

    // ---- Windows

    Control OnWindows()
    {
        var sets = new WrapPanel();
        var setTiles = new List<ToggleButton>();
        foreach (var (name, colors) in SnowSettings.LightSets)
        {
            var bulbs = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            foreach (var c in colors) bulbs.Children.Add(Picture(FlakeDesign.Bulb, 22, null, (uint)SkiaSharp.SKColor.Parse(c)));
            var t = Tile(new StackPanel { Spacing = 6, Children = { bulbs, Centered(Text(name, 12.5)) } }, name + " lights", _s.LightColors.SequenceEqual(colors), 124, 68);
            t.IsCheckedChanged += (_, _) =>
            {
                if (_showing) return;
                _s.LightColors = [.. colors];
                _showing = true; foreach (var o in setTiles) o.IsChecked = o == t; _showing = false;
                Apply();
            };
            setTiles.Add(t); sets.Children.Add(t);
        }
        var who = new WrapPanel();
        foreach (var (name, d) in new[] { ("Snowman", FlakeDesign.Snowman), ("Reindeer", FlakeDesign.Reindeer), ("Santa Claus", FlakeDesign.Santa) })
        {
            var t = Tile(new StackPanel { Spacing = 4, Children = { Picture(d, 96), Centered(Text(name, 14, true)) } }, name, _s.Characters.Contains(d), 160, 140);
            t.IsCheckedChanged += (_, _) => { if (t.IsChecked == true) _s.Characters.Add(d); else _s.Characters.Remove(d); Apply(); };
            who.Children.Add(t);
        }
        var now = new Button { Content = "Send one now", MinHeight = 40, VerticalContentAlignment = VerticalAlignment.Center, CornerRadius = new(8) };
        now.Click += (_, _) => { _preview.Summon(); SummonClicked?.Invoke(); };
        Control[] helper = [];
        if (Linux.Helper.Useful && !Linux.Helper.Working)
        {
            var note = Text("On Wayland, programs can't see where other windows are. A small GNOME helper tells Snowdrift, so lights, snow and visitors can sit on them. It never looks inside windows.", 13, false, Quiet);
            var add = new Button { Content = "Add the helper", MinHeight = 40, VerticalContentAlignment = VerticalAlignment.Center, CornerRadius = new(8) };
            add.Click += async (_, _) =>
            {
                add.IsEnabled = false;
                bool ok = await Linux.Helper.Install();
                note.Text = ok ? "Added. Sign out and in again, and your windows get their lights." : "That didn't work. Details are in " + Log.Path;
                add.IsEnabled = !ok;
            };
            helper = [Card("One more step for lights on windows", note, add)];
        }
        return Page([.. helper,
            Card("Christmas lights",
                Toggle("String lights along the top of every window", Os.Windows ? "Right above the minimize, maximize and close buttons, from edge to edge." : "From edge to edge.", () => _s.Lights, v => _s.Lights = v),
                sets,
                Choice("Pattern", ["Steady", "Soft twinkle", "Take turns", "Running"], (int)_s.LightMode, i => _s.LightMode = (LightMode)i),
                Slide("Bulb size", .5, 2.5, () => _s.LightSize, v => _s.LightSize = v, v => $"{v * 100:0}%"),
                Slide("Bulb spacing", .5, 4, () => _s.LightSpacing, v => _s.LightSpacing = v, v => $"{v * 100:0}%", true),
                Slide("Bulb height", .4, 2, () => _s.LightHeight, v => _s.LightHeight = v, v => $"{v * 100:0}%"),
                Slide("Wire dip", 0, 2, () => _s.LightDip, v => _s.LightDip = v, v => v < .02 ? "Straight" : $"{v * 100:0}%"),
                Slide("Space below bulbs", 0, 40, () => _s.LightGap, v => _s.LightGap = v, v => v < .5 ? "None" : $"{v:0} px"),
                Slide("Glow", 0, 1, () => _s.LightGlow, v => _s.LightGlow = v, v => v < .02 ? "Off" : $"{v * 100:0}%"),
                Toggle("Hang over the title bar", "Off: above the window when there's room. Maximized windows always hang them inside.", () => _s.LightsInside, v => _s.LightsInside = v)),
            Card("Settling snow and leaves",
                Toggle("Settle on windows", "Along the top edge. Dragging a window shakes some off.", () => _s.SettleOnWindows, v => _s.SettleOnWindows = v),
                Toggle(Os.Windows ? "Settle on the taskbar" : "Settle along the bottom of the screen", (Os.Windows ? "Or along the bottom of the screen when the taskbar is hidden. " : "") + "Leave this off to keep it to windows only.", () => _s.PileUp, v => _s.PileUp = v),
                Slide("Highest pile", 5, 200, () => _s.PileHeight, v => _s.PileHeight = v, v => $"{v:0} px", true)),
            Card("Visitors", Text("They pop up behind your windows, wave, and duck away again.", 13, false, Quiet), who,
                Choice("Where", ["On top and inside", "On top of windows", "Inside, at the top"], (int)_s.CharacterPlace, i => _s.CharacterPlace = (CharacterPlace)i),
                Choice("How often", ["Rarely", "Sometimes", "Often"], (int)_s.CharacterOften, i => _s.CharacterOften = (HowOften)i),
                Slide("Size", 40, 220, () => _s.CharacterSize, v => _s.CharacterSize = v, v => $"{v:0} px"),
                now)]);
    }

    // ---- Movement

    Control Movement() => _s.MatchWeather
        ? Page(Card("Movement", Text("The weather decides how much falls and how the wind blows. To change the speed and sway of snow, rain or leaves, pick one of them under What falls.")))
        : Page(
        Card("Falling",
            Slide("Amount", 0, 3000, () => _s.Amount, v => _s.Amount = (int)Math.Round(v), v => $"{v:0}", true),
            Slide("Speed", 5, 800, () => _s.Speed, v => _s.Speed = v, v => v < 40 ? "Very slow" : v < 90 ? "Gentle" : v < 180 ? "Steady" : v < 380 ? "Fast" : "Storm", true),
            Slide("Wind", -400, 400, () => _s.Wind, v => _s.Wind = Math.Abs(v) < 8 ? 0 : v, v => Math.Abs(v) < 8 ? "Calm" : $"{(v < 0 ? "←" : "→")} {Math.Abs(v) / 4:0}%"),
            Toggle("Gusts", "The wind changes now and then.", () => _s.Gusts, v => _s.Gusts = v)),
        Card("Drifting",
            Slide("Sway", 0, 1, () => _s.Sway, v => _s.Sway = v, v => $"{v * 100:0}%"),
            Slide("Spin", 0, 1, () => _s.Spin, v => _s.Spin = v, v => $"{v * 100:0}%"),
            Toggle("Move away from the mouse", null, () => _s.AvoidMouse, v => _s.AvoidMouse = v)));

    // ---- Program

    Control ProgramPage()
    {
        var (start, _) = Switch(Os.StartLabel, $"Snowdrift starts quietly {Os.Tray} when you sign in.", Store.StartsWithWindows, v => Store.StartsWithWindows = v);
        Control Copy(Control startRow)
        {
            if (Store.Portable) return Card("Portable copy", Text("Nothing is installed. Settings stay in the SnowdriftData folder beside the program.", 14, false, Quiet));
            if (!Os.Windows) return Card($"Snowdrift {Installer.Version}", startRow);
            if (Installer.RunningInstalled) return Card($"Installed, version {Installer.Version}", startRow);
            var b = new Button { Content = "Install or make a portable copy…", MinHeight = 40, VerticalContentAlignment = VerticalAlignment.Center, CornerRadius = new(8) };
            b.Click += (_, _) => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, "--install") { UseShellExecute = true });
            return Card($"Not installed, version {Installer.Version}", b, startRow);
        }
        var fps = new ComboBox { MinHeight = 40, MinWidth = 220, ItemsSource = new[] { "30, lightest", "60, smoother, twice the work", "120, for fast screens" }, SelectedIndex = _s.Fps < 45 ? 0 : _s.Fps < 90 ? 1 : 2 };
        AutomationProperties.SetName(fps, "Frames per second");
        fps.SelectionChanged += (_, _) => { _s.Fps = fps.SelectedIndex switch { 0 => 30, 2 => 120, _ => 60 }; Apply(); };
        var fpsRow = new Grid { ColumnDefinitions = new("*,Auto"), Children = { Text("Frames per second") } };
        Grid.SetColumn(fps, 1); fpsRow.Children.Add(fps);
        var reset = new Button { Content = "Reset the look and movement", MinHeight = 40, VerticalContentAlignment = VerticalAlignment.Center, CornerRadius = new(8) };
        reset.Click += (_, _) =>
        {
            Preset.All[0].Apply(_s);
            _s.Looks.Clear(); _s.AvoidMouse = _s.PileUp = false; _s.PileHeight = new SnowSettings().PileHeight;
            Rebuild(); Apply();
        };
        return Page(
            Copy(start),
            Os.Linux ? new Panel() : Card(null,
                Toggle("Pause with " + Os.PauseKeys, "Works from any program.", () => _s.Hotkey, v => _s.Hotkey = v)),
            Card("Drawing", fpsRow, !Os.Windows ? new Panel() : 
                Toggle("Compatible drawing", "Try this if you see no snow, or a black screen. It uses more processor power.",
                    () => _s.Drawing == DrawMode.Compatible, v => _s.Drawing = v ? DrawMode.Compatible : DrawMode.Automatic)),
            Card("Made by", Brand(26)),
            Card(null, reset, Text("If something goes wrong, the details are in " + Log.Path, 12.5, false, Quiet)));
    }
}
