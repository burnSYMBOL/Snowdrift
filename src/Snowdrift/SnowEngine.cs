using System.Diagnostics;
using Snowdrift.Core;

namespace Snowdrift;

/// <summary>Runs the snow on its own thread, so a busy settings window never makes it stutter.</summary>
sealed class SnowEngine : IDisposable
{
    sealed class Screen(ScreenInfo info)
    {
        public readonly ScreenInfo Info = info;
        public readonly SnowScene Scene = new();
        public IOverlay? Top, Bottom;
        public PlacePlan Plan = PlacePlan.Nothing;
        public IReadOnlyList<SceneWindow> Windows = [];
        public float Floor;
        public Box Whole => new(0, 0, Info.Bounds.W, Info.Bounds.H);
        public void Close() { Top?.Dispose(); Bottom?.Dispose(); Top = Bottom = null; }
    }

    readonly Thread _thread;
    readonly Func<IDesktop> _open;
    readonly List<Screen> _screens = [];
    IDesktop _desktop = null!;
    Atlas _atlas = null!;
    Batch _batch = null!;
    volatile SnowSettings _settings;
    volatile bool _paused, _stop, _summon;
    IGpu? _gpu;
    long _gpuRetryAt, _gpuWait = 30_000; // after trouble with the graphics card, when to try it again
    bool GpuResting => Environment.TickCount64 < _gpuRetryAt;
    int _failures;
    long _lastFailure;
    string _status = "";

    /// <summary>Raised on the snow thread when the pause shortcut is pressed.</summary>
    public event Action? HotkeyPressed;
    /// <summary>Raised on the snow thread with a short line for the settings window.</summary>
    public event Action<string>? StatusChanged;
    public string LastStatus => _status;
    /// <summary>Frames drawn so far, and the processor time they took. For the tests.</summary>
    public int Frames { get; private set; }

    public SnowEngine(SnowSettings s, Func<IDesktop> open)
    {
        _settings = s.Copy();
        _open = open;
        _thread = new Thread(Run) { IsBackground = true, Name = "Snow" };
        if (OperatingSystem.IsWindows()) _thread.SetApartmentState(ApartmentState.STA);
    }

    public void Start() => _thread.Start();
    public void Use(SnowSettings s) => _settings = s.Copy();
    /// <summary>Asks for a snowman, reindeer or Santa right now.</summary>
    public void Summon() => _summon = true;
    public bool Paused { get => _paused; set => _paused = value; }

    void Run()
    {
        try
        {
            _desktop = _open();
            _desktop.HotkeyPressed += () => HotkeyPressed?.Invoke();
        }
        catch (Exception e) { Log.Write("Can't start: " + e); Status(e is NotSupportedException ? e.Message : "Snow can't start on this computer. Details are in the log."); return; }
        _atlas = new();
        _batch = new(_atlas);
        try
        {
            while (!_stop)
            {
                try { Loop(); }
                catch (Exception e)
                {
                    // Graphics cards reset, drivers update, desktops restart: start over instead of giving up.
                    Log.Write("Snow stopped: " + e);
                    CloseAll();
                    long now = Environment.TickCount64;
                    _failures = now - _lastFailure < 15000 ? _failures + 1 : 1;
                    _lastFailure = now;
                    if (_failures >= 3 && !GpuResting) { RestGpu(); _failures = 0; Log.Write("Changing to compatible drawing."); }
                    // Something this computer lacks: say what, and look again now and then.
                    bool lacks = e is NotSupportedException;
                    Status(lacks ? e.Message : "Restarting the snow…");
                    for (int i = lacks ? 300 : _failures >= 3 ? 50 : 4; i > 0 && !_stop; i--) Thread.Sleep(100);
                }
            }
        }
        finally { CloseAll(); _atlas.Dispose(); _desktop.Dispose(); }
    }

    void Loop()
    {
        SnowSettings? used = null;
        uint[] colors = [];
        long screensAt = 0, orderAt = 0;
        bool plan = true;
        long last = Stopwatch.GetTimestamp();
        while (!_stop)
        {
            var s = _settings;
            long now = Environment.TickCount64;
            if (!ReferenceEquals(s, used))
            {
                _atlas.Use(s);
                colors = SnowScene.ColorsOf(s);
                _desktop.Hotkey(s.Hotkey);
                bool cpu = s.Drawing == DrawMode.Compatible && OperatingSystem.IsWindows() || GpuResting;
                if (cpu == (_gpu != null) || used == null) { CloseAll(); if (!cpu) OpenGpu(); }
                foreach (var o in Overlays()) o.HideFromCapture(s.HideFromCapture);
                used = s;
                screensAt = 0;
            }

            if (_paused)
            {
                foreach (var o in Overlays()) o.Show(false);
                Status("Paused");
                _desktop.Wait(.15, false);
                last = Stopwatch.GetTimestamp();
                plan = true;
                continue;
            }

            if (_gpu == null && s.Drawing != DrawMode.Compatible && !GpuResting)
            {
                // The graphics card may be back. Change over only once it really works.
                OpenGpu();
                if (_gpu is { } ready) { _gpu = null; CloseAll(); _gpu = ready; screensAt = 0; }
            }
            if (now >= screensAt) { screensAt = now + 1500; FindScreens(s); plan = true; }
            // Lights and snow on windows follow them while they're dragged, so this looks every frame, but it only plans when something moved.
            if (_desktop.Look() || plan) { MakePlans(s); plan = false; }
            if (now >= orderAt) { orderAt = now + 500; foreach (var o in Overlays()) o.KeepOrder(); }

            long t = Stopwatch.GetTimestamp();
            float dt = (float)((t - last) / (double)Stopwatch.Frequency);
            last = t;
            bool drew = false;
            if (_summon)
            {
                _summon = false;
                // On the screen whose front window can be decorated; the others would only wait for one.
                _screens.Where(o => o.Windows.Any(w => w.Decorate)).OrderByDescending(o => o.Info.Primary).FirstOrDefault()?.Scene.Summon();
            }
            foreach (var screen in _screens)
            {
                if (screen.Plan.Top == null && screen.Plan.Bottom == null) continue;
                var i = screen.Info;
                screen.Scene.Step(s, dt, i.Bounds.W, i.Bounds.H, i.Scale, screen.Floor, s.AvoidMouse ? _desktop.Mouse(i) : null, screen.Windows);
                Draw(screen, screen.Bottom, screen.Plan.Bottom != null, [], s, colors, false);
                Draw(screen, screen.Top, screen.Plan.Top != null, screen.Plan.TopClear, s, colors, true);
                drew = true;
            }
            if (drew) Frames++;

            Status(_screens.Count == 0 ? "No screen is switched on"
                : !drew ? (s.OnWallpaper || s.OnPrograms || s.OnTaskbar ? "Waiting: it's covered, or something is full screen" : "Choose where to show it")
                : $"{(s.Amount == 0 ? "Dry" : s.Effect switch { Effect.Leaves => "Leaves", Effect.Fireflies => "Fireflies", Effect.Rain => "Raining", _ => "Snowing" })} on {(_screens.Count == 1 ? "1 screen" : _screens.Count + " screens")}{(_gpu == null ? " (compatible drawing)" : "")}");
            double spent = (Stopwatch.GetTimestamp() - t) / (double)Stopwatch.Frequency;
            if (drew) _desktop.Wait(Math.Max(.001, 1.0 / (_gpu == null ? Math.Min(s.Fps, 30) : s.Fps) - spent), true);
            else _desktop.Wait(.15, false);
        }
    }

    IEnumerable<IOverlay> Overlays()
    {
        foreach (var s in _screens)
        {
            if (s.Bottom != null) yield return s.Bottom;
            if (s.Top != null) yield return s.Top;
        }
    }

    void Draw(Screen screen, IOverlay? o, bool on, IReadOnlyList<Box> clear, SnowSettings s, uint[] colors, bool top)
    {
        if (o == null || !on) return;
        _batch.Begin();
        screen.Scene.Draw(_batch, s, o.Place, screen.Whole, screen.Info.Scale, screen.Floor, clear, colors, top);
        _batch.End();
        o.Draw(_batch);
        o.Show(true); // after the first picture, so nothing old flashes up
    }

    /// <summary>All screens, also the ones that are switched off.</summary>
    public List<ScreenInfo> Known { get; private set; } = [];

    void FindScreens(SnowSettings s)
    {
        var now = (Known = _desktop.Screens()).Where(i => !s.SkippedScreens.Contains(i.Id)).ToList();
        foreach (var old in _screens.Where(o => !now.Contains(o.Info)).ToList()) { old.Close(); _screens.Remove(old); }
        foreach (var i in now.Where(i => _screens.All(o => o.Info != i)))
        {
            Log.Write($"Screen {i.Id}: {i.Bounds.W}x{i.Bounds.H} at {i.Bounds.X},{i.Bounds.Y}, {i.Scale * 100:0}%");
            _screens.Add(new Screen(i));
        }
        foreach (var screen in _screens)
        {
            if (screen.Top is { Alive: false }) { screen.Top.Dispose(); screen.Top = null; }
            if (screen.Bottom is { Alive: false }) { screen.Bottom.Dispose(); screen.Bottom = null; }
        }
    }

    void MakePlans(SnowSettings s)
    {
        foreach (var screen in _screens)
        {
            var v = _desktop.On(screen.Info);
            var whole = screen.Whole;
            screen.Floor = v.Taskbar.W > v.Taskbar.H && v.Taskbar.Bottom >= whole.H - 2 && v.Taskbar.Y > whole.H / 2 ? v.Taskbar.Y : whole.H;
            screen.Scene.Roof = v.Roof;
            screen.Windows = v.FullScreen || !s.Decorates || !v.Windows.Any(w => w.Decorate) ? [] : v.Windows;
            // To cut snow to programs every window counts; to skip hidden wallpaper snow only solid ones do.
            screen.Plan = PlacePlan.For(s, whole, v.Taskbar, s.OnPrograms ? v.Programs : v.Solid, v.FullScreen, screen.Windows.Count > 0);
            screen.Top = Overlay(screen, screen.Top, screen.Plan.Top, true, s);
            screen.Bottom = Overlay(screen, screen.Bottom, screen.Plan.Bottom, false, s);
        }
    }

    IOverlay? Overlay(Screen screen, IOverlay? o, Box? place, bool top, SnowSettings s)
    {
        if (place is not { } b) { o?.Show(false); return o; }
        if (o != null) { if (o.Place != b) o.Move(b); return o; }
        o = _desktop.Open(screen.Info, b, top, _gpu, _atlas);
        o.HideFromCapture(s.HideFromCapture);
        return o;
    }

    void RestGpu()
    {
        _gpuRetryAt = Environment.TickCount64 + _gpuWait;
        _gpuWait = Math.Min(_gpuWait * 2, 1_800_000);
    }

    void OpenGpu()
    {
        try { _gpu = _desktop.OpenGpu(_atlas); Log.Write("Drawing with " + _gpu.Name); }
        catch (Exception e) { _gpu = null; RestGpu(); Log.Write("No graphics card drawing: " + e.Message); }
    }

    void CloseAll()
    {
        foreach (var s in _screens) try { s.Close(); } catch (Exception e) { Log.Write("Closing: " + e.Message); }
        _screens.Clear();
        try { _gpu?.Dispose(); } catch (Exception e) { Log.Write("Closing the graphics card: " + e.Message); }
        _gpu = null;
    }

    void Status(string text)
    {
        if (text == _status) return;
        _status = text;
        StatusChanged?.Invoke(text);
    }

    public void Dispose()
    {
        _stop = true;
        if (_thread.IsAlive) _thread.Join(3000);
    }
}
