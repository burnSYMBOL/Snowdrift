using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Snowdrift.Core;

namespace Snowdrift;

static class Program
{
    const string ShowName = "Snowdrift.ShowSettings";
    public static EventWaitHandle? ShowRequest, QuitRequest;
    /// <summary>Set when this start is only for installing or uninstalling.</summary>
    public static bool Installing, Uninstalling;

    [STAThread]
    static int Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("Crash: " + e.ExceptionObject);
        if (args is ["--selftest", var picture]) return SelfTest.Run(picture);
        string version = typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "";
        if (!Os.Windows)
        {
            if (!Os.First(() => Dispatcher.UIThread.Post(() => (Application.Current as App)?.ShowWindow()))) return 0;
            Log.Write($"Snowdrift {version} on {System.Runtime.InteropServices.RuntimeInformation.OSDescription}, {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}");
            return Start(args);
        }
        Uninstalling = args.Contains("--uninstall");
        // The download named "Setup" is the same program; its name makes it start with the installer.
        Installing = !Uninstalling && (args.Contains("--install") || Path.GetFileName(Environment.ProcessPath ?? "").Contains("setup", StringComparison.OrdinalIgnoreCase));
        if (Installing || Uninstalling) return Start(args);
        using var one = new Mutex(true, Installer.MutexName, out bool first);
        ShowRequest = new EventWaitHandle(false, EventResetMode.AutoReset, ShowName);
        if (!first) { Windows.Native.AllowSetForegroundWindow(-1); ShowRequest.Set(); return 0; } // already running: open its settings instead
        Log.Write($"Snowdrift {version} on {Environment.OSVersion.Version}, {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}");
        QuitRequest = new EventWaitHandle(false, EventResetMode.AutoReset, Installer.QuitName);
        return Start(args);
    }

    static int Start(string[] args) =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont()
            // The settings window is small and quiet, so on a Mac it needs no place in the Dock; the snowflake in the menu bar opens it.
            .With(new MacOSPlatformOptions { ShowInDock = false })
            .StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
}

sealed class App : Application
{
    SnowEngine? _engine;
    MainWindow? _window;
    SnowSettings _settings = null!;
    readonly WeatherWatch _weather = new();
    NativeMenuItem? _pause;
    TrayIcon? _tray;

    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Dark;
        var fluent = new FluentTheme();
        fluent.Palettes[ThemeVariant.Dark] = new ColorPaletteResources { Accent = Color.Parse("#1BA0DD"), RegionColor = Ui.Night };
        Styles.Add(fluent);
        Styles.Add(new StyleInclude(new Uri("avares://Snowdrift")) { Source = new Uri("avares://Avalonia.Controls.ColorPicker/Themes/Fluent/Fluent.xaml") });
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime life)
        {
            if (Program.Installing || Program.Uninstalling)
            {
                new SetupWindow(Program.Uninstalling) { Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Snowdrift/app.ico"))) }.Show();
                base.OnFrameworkInitializationCompleted();
                return;
            }
            _settings = Store.Load();
            Store.RefreshStartEntry();
            _engine = new SnowEngine(_settings, Os.Desktop);
            MainWindow.FindScreens = () => _engine.Known;
            _weather.Changed += () => Dispatcher.UIThread.Post(Push);
            _engine.HotkeyPressed += () => Dispatcher.UIThread.Post(TogglePause);
            _engine.StatusChanged += t => Dispatcher.UIThread.Post(() => _window?.ShowStatus(t));
            life.Exit += (_, _) => { _window?.SaveNow(); _engine.Dispose(); };

            var icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Snowdrift/app.ico")));
            var open = new NativeMenuItem("Settings"); open.Click += (_, _) => ShowWindow();
            _pause = new NativeMenuItem("Pause snow"); _pause.Click += (_, _) => TogglePause();
            var quit = new NativeMenuItem("Quit Snowdrift"); quit.Click += (_, _) => Quit();
            _tray = new TrayIcon { Icon = icon, ToolTipText = "Snowdrift", Menu = new NativeMenu { open, _pause, new NativeMenuItemSeparator(), quit } };
            _tray.Clicked += (_, _) => ShowWindow();
            TrayIcon.SetIcons(this, [_tray]);

            Push();
            _engine.Start();
            if (life.Args?.Contains("--tray") != true) ShowWindow();
            if (Current?.TryGetFeature<IActivatableLifetime>() is { } mac) mac.Activated += (_, e) => { if (e.Kind == ActivationKind.Reopen) ShowWindow(); };
            if (Os.Windows) new Thread(() => { while (Program.ShowRequest!.WaitOne()) Dispatcher.UIThread.Post(ShowWindow); }) { IsBackground = true }.Start();
            if (Os.Windows) new Thread(() => { if (Program.QuitRequest!.WaitOne()) Dispatcher.UIThread.Post(Quit); }) { IsBackground = true }.Start(); // an update is waiting
        }
        base.OnFrameworkInitializationCompleted();
    }

    void Push()
    {
        var s = _weather.Apply(_settings);
        _engine!.Use(s);
        _window?.ShowNow(s, _weather.Words);
    }

    /// <summary>The settings window only exists while it's open, so a quiet Snowdrift stays small.</summary>
    public void ShowWindow()
    {
        if (_engine == null) return;
        if (_window == null)
        {
            var w = _window = new MainWindow(_settings) { Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Snowdrift/app.ico"))) };
            w.Changed += _ => Push();
            w.SummonClicked += _engine.Summon;
            w.PauseClicked += TogglePause;
            w.QuitClicked += Quit;
            w.Closed += (_, _) =>
            {
                if (_window == w) _window = null;
                // Give the memory back once the window is really gone.
                DispatcherTimer.RunOnce(() => { GC.Collect(2, GCCollectionMode.Aggressive, true, true); }, TimeSpan.FromSeconds(2));
            };
            w.ShowStatus(_engine.LastStatus);
            w.ShowPaused(_engine.Paused);
            Push();
        }
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    void TogglePause()
    {
        _engine!.Paused = !_engine.Paused;
        _pause!.Header = _engine.Paused ? "Let it snow" : "Pause snow";
        _window?.ShowPaused(_engine.Paused);
    }

    void Quit()
    {
        _tray!.IsVisible = false;
        (ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
    }
}
