using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkiaSharp;
using Snowdrift;
using Snowdrift.Core;
using Checks;
using Effect = Snowdrift.Core.Effect;

if (args is ["movie", var movie, var file]) return Movie.Make(movie, file);
string dir = args.Length > 0 ? args[0] : Path.Combine(Path.GetTempPath(), "snowdrift-checks");
Directory.CreateDirectory(dir);
string only = args.Length > 1 ? args[1] : ""; // rules, art, gpu or ui; all when left out
bool Part(string p) => only == "" || only == p;
int bad = 0;
void Is(bool ok, string what) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + what); if (!ok) bad++; }

if (Part("rules"))
{
// ---- Where snow is shown: checks pixels of a pretend desktop for every combination of the three switches.
var screen = new Box(1920, 0, 1920, 1080);      // a second screen, so mixed-up corners would show
var bar = new Box(1920, 1032, 1920, 48);
Box[] programs = [new(2100, 100, 800, 600), new(2600, 400, 900, 650)]; // the second overlaps the taskbar
(string Name, int X, int Y)[] spots = [("wall", 1950, 50), ("prog", 2200, 200), ("both", 2700, 500), ("bar", 2000, 1050)];
for (int m = 0; m < 8; m++)
{
    var s = new SnowSettings { OnWallpaper = (m & 1) != 0, OnPrograms = (m & 2) != 0, OnTaskbar = (m & 4) != 0 };
    var plan = PlacePlan.For(s, screen, bar, programs, false);
    bool ok = true;
    foreach (var (name, x, y) in spots)
    {
        bool top = plan.Top is { } t && t.Has(x, y) && !plan.TopClear.Any(c => c.Has(x, y));
        bool bottom = plan.Bottom is { } b && b.Has(x, y) && name == "wall"; // behind programs and taskbar
        bool want = name switch { "wall" => s.OnWallpaper, "bar" => s.OnTaskbar, _ => s.OnPrograms };
        if ((top || bottom) != want) { ok = false; Console.WriteLine($"   {name}: got {top || bottom}"); }
    }
    Is(ok, $"places: wallpaper {s.OnWallpaper}, programs {s.OnPrograms}, taskbar {s.OnTaskbar}");
}
var all = new SnowSettings();
Is(PlacePlan.For(all, screen, bar, [screen], true) == PlacePlan.Nothing, "full-screen game hides everything");
Is(PlacePlan.For(new() { HideInFullScreen = false }, screen, bar, [screen], true).Top == screen, "…unless told not to");
Is(PlacePlan.For(new() { OnPrograms = false }, screen, bar, [new(1920, 0, 1920, 1032)], false) is { Bottom: null, Top: not null }, "covered wallpaper isn't drawn, the taskbar still is");
Is(PlacePlan.For(new() { OnPrograms = false }, screen, new(1920, 1078, 1920, 48), [], false).Top == null, "hidden taskbar gets no snow");
var rnd = new Random(5);
bool cover = true;
for (int k = 0; k < 200; k++)
{
    var boxes = Enumerable.Range(0, 8).Select(_ => new Box(rnd.Next(-20, 90), rnd.Next(-20, 90), rnd.Next(1, 50), rnd.Next(1, 50))).ToList();
    var free = PlacePlan.Uncovered(new(0, 0, 100, 100), boxes);
    for (int x = 0; x < 100; x += 3) for (int y = 0; y < 100; y += 3)
        if (free.Count(f => f.Has(x, y)) != (boxes.Any(b => b.Has(x, y)) ? 0 : 1)) cover = false;
}
Is(cover, "uncovered areas are exact and never overlap (200 random desktops)");

// ---- Settings
var odd = SnowSettings.FromJson("{\"MinSize\":500,\"MaxSize\":-3,\"Colors\":[\"nope\"],\"Designs\":[],\"Amount\":999999,\"Speed\":1e999}");
Is(odd.MinSize <= odd.MaxSize && odd.Colors.Count == 1 && odd.Designs.SequenceEqual(all.Designs) && odd.Amount == 3000, "strange settings are repaired");
Is(SnowSettings.FromJson("garbage").Amount == all.Amount && SnowSettings.FromJson("{\"Designs\":[\"Nonsense\"]}").Designs.Count > 0, "a damaged file gives the defaults");
Is(SnowSettings.FromJson(new SnowSettings { Wind = -50, Designs = [FlakeDesign.Heart] }.ToJson()) is { Wind: -50, Designs: [FlakeDesign.Heart] }, "settings survive saving");

// ---- Falling snow
{
    var s = new SnowSettings { Amount = 400, PileUp = true, PileHeight = 40, Wind = 120, Gusts = true, AvoidMouse = true };
    var sc = new SnowScene(3);
    for (int i = 0; i < 60 * 240; i++) sc.Step(s, 1 / 60f, 1920, 1080, 1, 1032, (900, 500));
    Is(sc.Count == 400, $"keeps {s.Amount} flakes after 4 minutes");
    Is(sc.TallestPile is > 8 and < 60, $"snow piles up and stays under the limit ({sc.TallestPile:0.0} px of {s.PileHeight})");
    s.PileUp = false; s.Amount = 50;
    for (int i = 0; i < 60 * 4; i++) sc.Step(s, 1 / 60f, 1920, 1080, 1, 1032, null);
    Is(sc.Count == 50 && sc.TallestPile < .1f, "fewer flakes fade away and the pile melts when switched off");
    s.Amount = 0;
    for (int i = 0; i < 60 * 2; i++) sc.Step(s, 1 / 60f, 1920, 1080, 1, 1032, null);
    Is(sc.Count == 0, "amount 0 means no snow");
}

// ---- What falls: every effect keeps its own look
{
    var s = new SnowSettings { MinSize = 11, Designs = [FlakeDesign.Heart] };
    s.SwitchTo(Effect.Leaves);
    Is(s.Designs.Contains(FlakeDesign.Maple) && s.MinSize == 16, "leaves bring their own look");
    s.Speed = 99;
    s = SnowSettings.FromJson(s.ToJson());
    s.SwitchTo(Effect.Snow);
    Is(s is { MinSize: 11, Designs: [FlakeDesign.Heart] }, "going back to snow brings the old look back, also after saving");
    s.SwitchTo(Effect.Leaves); Is(s.Speed == 99, "…and the leaves kept theirs");
    var old = SnowSettings.FromJson("{\"OnTaskbar\":false,\"PileUp\":true,\"MinSize\":9,\"Designs\":[\"Classic\"]}");
    Is(old is { OnTaskbar: false, PileUp: true, MinSize: 9, Effect: Effect.Snow, Designs: [FlakeDesign.Classic] }, "settings from 1.0.0 still work");
}

// ---- Defaults, updates and presets
{
    var s = new SnowSettings();
    Is(s is { MinSize: 2, MaxSize: 2, Realistic: true, Fps: 30 }, "flakes are 2 pixels by default");
    Is(SnowSettings.FromJson("{\"Version\":3,\"MinSize\":2,\"MaxSize\":6,\"Fps\":60}") is { MinSize: 2, MaxSize: 2, Fps: 60 }, "the old default from 3.0 becomes the new one");
    Is(SnowSettings.FromJson("{\"Version\":4,\"MinSize\":2,\"MaxSize\":6}") is { MaxSize: 6 }, "…but 2 to 6 can still be chosen");
    Is(SnowSettings.FromJson("{\"MinSize\":5,\"MaxSize\":74,\"Fps\":60}") is { MinSize: 2, MaxSize: 2, Fps: 30 }, "old defaults from 2.0 become the new ones");
    Is(SnowSettings.FromJson("{\"MinSize\":7,\"MaxSize\":21,\"Fps\":120}") is { MinSize: 7, MaxSize: 21, Fps: 120 }, "…but sizes the user picked stay");
    s.MaxSize = 60; s.Fps = 60; Is(SnowSettings.FromJson(s.ToJson()) is { MaxSize: 60, Fps: 60 }, "…and nothing changes twice");
    s = new() { Wind = 77, Lights = false, OnTaskbar = false }; s.SaveLook("  Stormy  ");
    s.SwitchTo(Effect.Leaves); s.Speed = 44; s.Lights = true; s.OnTaskbar = true; s.SaveLook("Autumn"); s.SaveLook("AUTUMN"); s.SaveLook(" ");
    s = SnowSettings.FromJson(s.ToJson());
    Is(s.MyLooks.Select(l => l.Name).SequenceEqual(["Stormy", "AUTUMN"]), "presets are saved under a name, and the same name replaces");
    s.UseSaved(s.MyLooks[0]);
    Is(s is { Effect: Effect.Snow, Wind: 77, Lights: false, OnTaskbar: true, MyLooks.Count: 2 }, "a preset brings back everything but the places");
    s.UseSaved(s.MyLooks[1]); Is(s is { Effect: Effect.Leaves, Speed: 44, Lights: true }, "…and the other one too");
    Is(!s.MyLooks[0].Settings.ToJson().Contains("Stormy"), "presets don't contain each other");
}

// ---- Weather
{
    string json = "{\"current\":{\"temperature_2m\":-3.5,\"is_day\":0,\"weather_code\":75,\"wind_speed_10m\":20.0,\"wind_direction_10m\":270}}";
    var w = Weather.Parse(json);
    var now = w.Into(new SnowSettings { Amount = 100 }, new(2026, 12, 25));
    Is(now is { Effect: Effect.Snow, Amount: 200 } && now.Wind is > 90 and < 110, "heavy snow with a west wind blows to the right");
    var dry = w with { Code = 0, Temperature = 20 };
    Is((w with { Code = 63 }).Into(new(), new(2026, 7, 1)).Effect == Effect.Rain, "rain rains");
    Is(dry.Into(new(), new(2026, 10, 5)).Effect == Effect.Leaves, "a dry autumn day has leaves");
    Is(dry.Into(new() { Latitude = -33 }, new(2026, 4, 5)).Effect == Effect.Leaves, "…in April south of the equator");
    Is(dry.Into(new(), new(2026, 7, 5)).Effect == Effect.Fireflies && (dry with { Day = true }).Into(new(), new(2026, 7, 5)).Amount == 0, "fireflies only on warm summer nights");
    Is(dry.Into(new() { WhenDry = DryChoice.Nothing }, new(2026, 10, 5)).Amount == 0, "nothing falls when dry, if you like");
    try
    {
        var towns = await Weather.Find("London");
        var live = await Weather.Now(towns[0].Latitude, towns[0].Longitude);
        Is(towns.Count > 1 && live.Temperature is > -60 and < 60, $"the real weather service answers ({towns[0].Name}: {live.Words}, {live.Temperature} °C)");
    }
    catch (HttpRequestException e) { Console.WriteLine("info  no internet, weather service not tried: " + e.Message); }
}

// ---- On windows
{
    var s = new SnowSettings { Amount = 700, PileUp = false, PileHeight = 40, CharacterOften = HowOften.Often };
    SceneWindow front = new(1, new(300, 300, 700, 500), true, true), behind = new(2, new(600, 420, 900, 500), true, true), big = new(3, new(0, 0, 1920, 1080), true, true);
    var sc = new SnowScene(3);
    int most = 0;
    for (int i = 0; i < 60 * 200; i++) { sc.Step(s, 1 / 60f, 1920, 1080, 1, 1080, null, [front, behind]); most = Math.Max(most, sc.Visitors); }
    Is(sc.TallestOnWindows is > 8 and < 42 && sc.TallestPile == 0, $"snow settles on windows only, not on the taskbar ({sc.TallestOnWindows:0.0} px)");
    Is(most is > 0 and <= 4, $"visitors come, at most {most} at once");
    float before = sc.TallestOnWindows;
    sc.Step(s, 1 / 60f, 1920, 1080, 1, 1080, null, [front with { Box = new(1100, 300, 700, 500) }, behind with { Box = new(100, 420, 900, 500) }]);
    Is(sc.TallestOnWindows < before * .7f, "dragging a window shakes snow off");
    sc.Step(s, 1 / 60f, 1920, 1080, 1, 1080, null, []);
    Is(sc.TallestOnWindows == 0 && sc.Visitors == 0, "closing the windows takes everything with them");
    var top = new SnowScene(3);
    for (int i = 0; i < 60 * 60; i++) top.Step(s, 1 / 60f, 1920, 1080, 1, 1080, null, [big]);
    Is(top.TallestOnWindows == 0 && top.Visitors > 0, "a maximized window gets no pile, but visitors inside");
    s.CharacterPlace = CharacterPlace.OnTop; top = new(3);
    for (int i = 0; i < 60 * 20; i++) top.Step(s, 1 / 60f, 1920, 1080, 1, 1080, null, [big]);
    Is(top.Visitors == 0, "…unless they may only stand on top");
    s.Characters = []; s.SettleOnWindows = false; top = new(3);
    for (int i = 0; i < 60 * 40; i++) top.Step(s, 1 / 60f, 1920, 1080, 1, 1080, null, [front]);
    Is(top.Visitors == 0 && top.TallestOnWindows == 0, "switched off means off");
    s.SwitchTo(Effect.Leaves); s.SettleOnWindows = true; s.Amount = 100; top = new(3);
    for (int i = 0; i < 60 * 90; i++) top.Step(s, 1 / 60f, 1920, 1080, 1, 1080, null, [front]);
    Is(top.Count == 100, "leaves settle and the number stays right");
    var plan = PlacePlan.For(new() { OnPrograms = false, OnTaskbar = false }, screen, bar, programs, false, true);
    Is(plan.Bottom == screen && plan.Top == screen && plan.TopClear is [var c] && c == screen, "wallpaper only still shows lights on windows");
    Is(PlacePlan.For(new() { OnPrograms = false }, screen, bar, programs, true, true) == PlacePlan.Nothing, "…but not over a full-screen game");
}
}

// ---- Pictures
using var atlas = new Atlas();
using var painter = new SkiaPainter(atlas);
if (Part("art"))
{
{
    var designs = Enum.GetValues<FlakeDesign>().Where(d => d != FlakeDesign.Custom && d < FlakeDesign.RealFlake).ToArray();
    using var b = new SKBitmap(1400, 420);
    using var c = new SKCanvas(b);
    c.Clear(new SKColor(24, 40, 78));
    using var white = new SKPaint { Color = SKColors.White }; c.DrawRect(0, 210, 1400, 210, white);
    painter.Draw(c, p =>
    {
    for (int i = 0; i < designs.Length; i++)
        for (int row = 0; row < 2; row++)
        {
            float x = 50 + i * 100, y = row * 210;
            p.Sprite(new(designs[i], 0xFFFFFFFF, row == 1, 256), x, y + 60, 90, 90, 0, 1);
            p.Sprite(new(designs[i], 0xFFFFFFFF, row == 1, 32), x - 20, y + 150, 30, 30, .3f, 1);
            p.Sprite(new(designs[i], 0xFFFFFFFF, row == 1, 16), x + 20, y + 150, 14, 14, .3f, 1);
            p.Sprite(new(designs[i], 0xFFFFFFFF, row == 1, 8), x + 38, y + 150, 6, 6, .3f, 1);
        }
    });
    Save(b, "designs");
}
{
    using var b = new SKBitmap(1500, 620);
    using var c = new SKCanvas(b);
    c.Clear(new SKColor(46, 70, 118));
    painter.Draw(c, p =>
    {
    foreach (var (d, i) in new[] { FlakeDesign.Snowman, FlakeDesign.Reindeer, FlakeDesign.Santa }.Select((d, i) => (d, i)))
        for (int k = 0; k < 2; k++) p.Sprite(new(d, 0xFFFFFFFF, false, 256, (byte)(k == 0 ? 0 : 7)), 130 + i * 500 + k * 240, 130, 240, 240, 0, 1);
    string[] cols = ["#D9481C", "#F08A24", "#F2B632", "#A83A24"];
    for (int i = 0; i < 4; i++) p.Sprite(new((FlakeDesign)((int)FlakeDesign.Maple + i), (uint)SKColor.Parse(cols[i]), false, 256), 90 + i * 170, 360, 150, 150, 0, 1);
    for (int i = 0; i < 5; i++) for (int o = 0; o < 2; o++) p.Sprite(new(FlakeDesign.Bulb, (uint)SKColor.Parse(SnowSettings.LightSets[0].Colors[i]), false, 128, (byte)o), 800 + i * 80 + o * 0, 320 + o * 90, 80, 80, 0, 1);
    p.Sprite(new(FlakeDesign.Firefly, 0xFFF4FF8A, false, 256), 1330, 360, 150, 150, 0, 1);
    for (int i = 0; i < 8; i++) for (int o = 0; o < 2; o++) p.Sprite(new(FlakeDesign.RealFlake, 0xFFFFFFFF, true, 256, (byte)i, (byte)(o * 3), true), 60 + i * 104, 480 + o * 90, 100, 100, 0, 1);
    p.Sprite(new(FlakeDesign.Fern, 0xFFFFFFFF, true, 256, 0, 0, true), 950, 530, 130, 130, 0, 1);
    p.Sprite(new(FlakeDesign.Classic, 0xFFFFFFFF, true, 256, 0, 1, true), 1120, 530, 130, 130, 0, 1);
    p.Sprite(new(FlakeDesign.Classic, 0xFFFFFFFF, true, 256, 0, 3, true), 1290, 530, 130, 130, 0, 1);
    });
    Save(b, "scene-art");
}
Demo("real", s => Preset.All[0].Apply(s), 90);
Demo("blizzard-real", s => { Preset.All[0].Apply(s); s.Speed = 330; s.Wind = 240; }, 40);
Demo("bulbs-wide-short", s => { s.LightSpacing = 2; s.LightHeight = .5; s.LightDip = .3; s.LightGap = 8; s.LightSize = 1.5; }, 60);
Demo("bulbs-close-tall", s => { s.LightSpacing = .5; s.LightHeight = 1.8; s.LightDip = 0; s.LightSize = 1.5; }, 60);
Demo("real-large", s => { s.MinSize = 5; s.MaxSize = 60; s.Amount = 350; }, 60);
Demo("leaves", s => { s.SwitchTo(Effect.Leaves); s.Realistic = true; s.PileUp = true; }, 60);
Demo("fireflies", s => s.SwitchTo(Effect.Fireflies), 30);
Demo("rain", s => s.SwitchTo(Effect.Rain), 30);
foreach (var (name, w, pr, t) in new[] { ("everything", true, true, true), ("wallpaper-taskbar", true, false, true), ("programs-only", false, true, false) })
{
    var s = new SnowSettings { OnWallpaper = w, OnPrograms = pr, OnTaskbar = t, PileUp = true, Amount = 420 };
    var sc = new SnowScene(4);
    var scr = new Box(0, 0, 1920, 1080); var tb = new Box(0, 1032, 1920, 48);
    Box[] wins = [new(180, 100, 800, 600), new(700, 380, 900, 560)];
    for (int i = 0; i < 60 * 150; i++) sc.Step(s, 1 / 60f, 1920, 1080, 1, 1032, null);
    var plan = PlacePlan.For(s, scr, tb, wins, false);
    using var desk = new SKBitmap(1920, 1080);
    using var c = new SKCanvas(desk);
    void Layer(Box? at, IReadOnlyList<Box> clear)
    {
        if (at is not { } box) return;
        using var lb = new SKBitmap(new SKImageInfo(box.W, box.H, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var lc = new SKCanvas(lb); lc.Clear();
        atlas.Use(s); painter.Draw(lc, p => sc.Draw(p, s, box, scr, 1, 1032, clear, SnowScene.ColorsOf(s)));
        lc.Flush();
        c.DrawBitmap(lb, box.X, box.Y);
    }
    using var pt = new SKPaint { Color = new(30, 70, 120) };
    c.DrawRect(0, 0, 1920, 1080, pt);
    Layer(plan.Bottom, []);
    foreach (var (win, col) in wins.Zip([new SKColor(250, 250, 250), new SKColor(40, 42, 50)])) { pt.Color = col; c.DrawRect(win.X, win.Y, win.W, win.H, pt); }
    pt.Color = new(24, 26, 32); c.DrawRect(0, 1032, 1920, 48, pt);
    Layer(plan.Top, plan.TopClear);
    Save(desk, "desktop-" + name);
}
{
    // What one frame costs the processor on a 2880x1800 laptop at 200%: moving and collecting everything, and then, only without a graphics card, drawing it.
    var s = new SnowSettings(); var sc = new SnowScene(4); var scr = new Box(0, 0, 2880, 1800);
    SceneWindow[] wins = [new(1, new(300, 300, 1400, 900), true, true), new(2, new(1000, 500, 1500, 1000), true, true)];
    using var b = new SKBitmap(new SKImageInfo(2880, 1800, SKColorType.Bgra8888, SKAlphaType.Premul));
    using var c = new SKCanvas(b);
    var colors = SnowScene.ColorsOf(s);
    double think = 0, draw = 0; long bytes = 0;
    atlas.Use(s);
    for (int i = 0; i < 400; i++)
    {
        long had = GC.GetAllocatedBytesForCurrentThread();
        var w = Stopwatch.StartNew();
        sc.Step(s, 1 / 30f, 2880, 1800, 2, 1800, null, wins);
        painter.Batch.Begin(); sc.Draw(painter.Batch, s, scr, scr, 2, 1800, [], colors, true); painter.Batch.End();
        double t = w.Elapsed.TotalMilliseconds;
        if (i >= 300) { think += t / 100; bytes += (GC.GetAllocatedBytesForCurrentThread() - had) / 100; }
        if (i < 380) continue;
        w.Restart(); c.Clear(); painter.Paint(c, painter.Batch); c.Flush(); draw += w.Elapsed.TotalMilliseconds / 20;
    }
    Console.WriteLine($"info  one frame with everything on: {think:0.00} ms of processor time ({painter.Batch.Quads} pieces, {painter.Batch.Parts.Count} draws, {bytes} bytes of garbage); compatible drawing adds {draw:0.0} ms");
    Is(think < 3, "a frame costs under 3 ms, even in this slow test build");
}

}

if (Part("gpu") && OperatingSystem.IsMacOS()) bad += GpuChecks.Run(dir, Is);

if (Part("ui"))
{
// ---- The real settings window
Store.Folder = Path.Combine(dir, "data");
AppBuilder.Configure<App>().UseSkia().WithInterFont().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
var done = new CancellationTokenSource();
Dispatcher.UIThread.Post(async () =>
{
    try
    {
        // A picture of the user's own, to try that path as well.
        string own = Path.Combine(dir, "own.png");
        using (var pic = FlakeArt.Render(new(FlakeDesign.Heart, 0xFFFF5577, false, 512))) using (var f = File.Create(own)) pic.Encode(f, SKEncodedImageFormat.Png, 90);
        var settings = new SnowSettings { CustomImage = own };
        SnowSettings? sent = null; int sends = 0;
        var w = new MainWindow(settings);
        w.Changed += s => { sent = s; sends++; };
        w.ShowStatus("Snowing on 1 screen");
        w.Show();
        async Task Wait(int ms) { for (var t = Stopwatch.StartNew(); t.ElapsedMilliseconds < ms;) { AvaloniaHeadlessPlatform.ForceRenderTimerTick(); await Task.Delay(16); } }
        async Task Shot(string name) { await Wait(500); w.CaptureRenderedFrame()?.Save(Path.Combine(dir, name + ".png")); }
        T Named<T>(string name) where T : Control => w.GetVisualDescendants().OfType<T>().First(t => Avalonia.Automation.AutomationProperties.GetName(t) == name);
        await Wait(1500);
        Is(sends == 0, "opening the window changes nothing");
        await Shot("ui-1-falls");
        Is(settings.Lights && w.Tabs.Items.Count == 5, "five pages");
        w.Tabs.SelectedIndex = 2; await Shot("ui-1-windows");
        Named<Slider>("Bulb spacing").Value = 1; Named<Slider>("Bulb height").Value = 0;
        Is(settings is { LightSpacing: 4, LightHeight: .4 } && w.GetVisualDescendants().OfType<Button>().Count(b => Avalonia.Automation.AutomationProperties.GetName(b) == "Open burnsymbol.com") >= 3, "bulbs can be spaced and resized, and the brand is there");
        (settings.LightSpacing, settings.LightHeight) = (1, 1);
        w.GetVisualDescendants().OfType<ScrollViewer>().First(v => v.Viewport.Width > 400).Offset = new(0, 5000); await Shot("ui-1-windows-end");
        Named<ToggleButton>("Santa Claus").IsChecked = false; Is(!settings.Characters.Contains(FlakeDesign.Santa), "Santa can stay home");
        Named<ToggleButton>("Candy cane lights").IsChecked = true;
        Is(settings.LightColors.Count == 2 && Named<ToggleButton>("Classic lights").IsChecked == false, "one set of lights at a time");
        w.Tabs.SelectedIndex = 0; await Wait(200);
        Named<ToggleButton>("Autumn leaves").IsChecked = true; await Wait(200);
        Is(settings.Effect == Effect.Leaves && Named<ToggleButton>("Autumn leaves").IsChecked == true && Named<ToggleButton>("Snow").IsChecked == false, "picking leaves changes the page");
        await Shot("ui-1-leaves");
        Named<ToggleButton>("Match my weather").IsChecked = true; await Wait(200);
        Is(settings.MatchWeather, "weather can be picked"); w.ShowNow(settings, "Now light snow, -2 °C (28 °F), wind 12 km/h"); await Shot("ui-1-weather");
        w.Tabs.SelectedIndex = 1; await Shot("ui-1-weather-movement"); w.Tabs.SelectedIndex = 0;
        Named<ToggleButton>("Snow").IsChecked = true; await Wait(200);
        Is(settings is { MatchWeather: false, Effect: Effect.Snow }, "…and left again");
        w.Tabs.SelectedIndex = 3; await Shot("ui-1-where");
        Named<ToggleButton>("Programs").IsChecked = false;
        Is(sent is { OnPrograms: false, OnWallpaper: true }, "Programs switch reaches the snow");
        await Shot("ui-1b-where-off");
        w.Tabs.SelectedIndex = 0; await Shot("ui-2-flakes");
        Named<ToggleButton>("Heart").IsChecked = true;
        Is(settings.Designs.Contains(FlakeDesign.Heart), "picking a design adds it");
        foreach (var t in w.GetVisualDescendants().OfType<ToggleButton>().Where(t => t.Width == 92 && t.IsChecked == true).ToList()) t.IsChecked = false;
        Is(settings.Designs.Count == 1, "the last design can't be switched off");
        Named<Slider>("Smallest").Value = 1;
        Is(settings.MinSize == 200 && settings.MaxSize == 200 && Named<Slider>("Largest").Value > .99, "smallest pushes largest along");
        w.GetVisualDescendants().OfType<Button>().First(b => b.Content as string == "Golden night").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Wait(300);
        Is(settings.Twinkle && settings.Designs.SequenceEqual([FlakeDesign.Sparkle, FlakeDesign.Star, FlakeDesign.Compass]) && settings.Colors.Count == 3 && settings is { OnPrograms: false, MinSize: 6, MaxSize: 26 },
            "a quick look sets the look, exactly, and leaves the places alone");
        Is(Named<ToggleButton>("Star").IsChecked == true && Named<ToggleButton>("Fern").IsChecked == false, "…and the tiles show it");
        await Shot("ui-3-golden");
        var sv = w.GetVisualDescendants().OfType<ScrollViewer>().First(v => v.Extent.Height > v.Viewport.Height + 50 && v.Viewport.Width > 400);
        sv.Offset = new Vector(0, 420); await Shot("ui-4-flakes-more"); sv.Offset = new Vector(0, 2000); await Shot("ui-5-flakes-end");
        w.Tabs.SelectedIndex = 1; await Shot("ui-6-movement");
        w.Tabs.SelectedIndex = 4; await Shot("ui-7-program");
        foreach (bool un in new[] { false, true }) { var sw = new SetupWindow(un); sw.Show(); await Wait(1500); sw.CaptureRenderedFrame()?.Save(Path.Combine(dir, un ? "ui-uninstall.png" : "ui-install.png")); sw.Hide(); }
        w.Tabs.SelectedIndex = 0;
        Button Pill(string text) => w.GetVisualDescendants().OfType<Button>().First(b => b.Content as string == text);
        void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click(Pill("Save this look…")); await Wait(200);
        Named<TextBox>("Name for this preset").Text = "My golden"; await Shot("ui-9-naming"); Click(Pill("Save")); await Wait(200);
        Is(settings.MyLooks is [{ Name: "My golden" }] && Store.Load().MyLooks.Count == 1, "a preset can be saved from the window");
        Click(Pill("Real snow")); await Wait(200); Is(settings is { MinSize: 2, MaxSize: 2 }, "real snow is 2 pixels");
        await Shot("ui-9-presets"); Click(Pill("My golden")); await Wait(200); Is(settings.Twinkle && settings.MaxSize == 26, "…and one click brings it back");
        Click(Named<Button>("Delete My golden")); await Wait(200); await Shot("ui-9-delete"); Is(settings.MyLooks.Count == 1, "deleting asks first");
        Click(Pill("Delete “My golden”")); await Wait(200); Is(settings.MyLooks.Count == 0, "…and then deletes");
        w.Width = 660; w.Height = 560; w.Tabs.SelectedIndex = 0; await Shot("ui-8-small");
        w.SaveNow();
        Is(Store.Load().ToJson() == settings.ToJson(), "settings are saved and read back");
        w.Close(); Is(!w.IsVisible, "closing closes the window"); w = new MainWindow(settings); w.Show(); await Wait(300); Is(w.IsVisible, "…and it opens again"); w.Close();
    }
    catch (Exception e) { Is(false, e.ToString()); }
    done.Cancel();
});
Dispatcher.UIThread.MainLoop(done.Token);
}
Console.WriteLine(bad == 0 ? "All checks passed" : bad + " FAILED");
return bad == 0 ? 0 : 1;

void Save(SKBitmap b, string name) { using var f = File.Create(Path.Combine(dir, name + ".png")); b.Encode(f, SKEncodedImageFormat.Png, 90); }

// A pretend desktop with two windows, after some seconds of the given settings.
void Demo(string name, Action<SnowSettings> set, int seconds)
{
    var s = new SnowSettings { CharacterOften = HowOften.Often }; set(s); s.Clean();
    var scr = new Box(0, 0, 1920, 1080);
    SceneWindow[] wins = [new(1, new(760, 420, 940, 560), true, true), new(2, new(160, 180, 860, 600), true, true)];
    var sc = new SnowScene(4);
    for (int i = 0; i < 60 * seconds; i++) sc.Step(s, 1 / 60f, 1920, 1080, 1, 1080, null, wins);
    using var desk = new SKBitmap(1920, 1080);
    using var c = new SKCanvas(desk);
    Wallpaper.Draw(c, 1920, 1080, s.Effect);
    foreach (var w in wins.Reverse()) Wallpaper.Window(c, w.Box, w.Id == 1);
    atlas.Use(s); painter.Draw(c, p => sc.Draw(p, s, scr, scr, 1, 1080, [], SnowScene.ColorsOf(s), true));
    Save(desk, "demo-" + name);
}
