using System.Net.Sockets;

namespace Snowdrift;

/// <summary>What differs between Windows, macOS and Linux outside the snow itself: words, starting at sign-in, and running only once.</summary>
static class Os
{
    public static readonly bool Windows = OperatingSystem.IsWindows(), Mac = OperatingSystem.IsMacOS(), Linux = OperatingSystem.IsLinux();
    public static string Tray => Windows ? "by the clock" : Mac ? "in the menu bar" : "in the top bar";
    public static string Bar => Windows ? "taskbar" : "Dock";
    public static string BarTitle => Windows ? "Taskbar" : "Dock";
    public static string StartLabel => Windows ? "Start with Windows" : "Open when I sign in";
    public static string PauseKeys => Mac ? "Control + Option + F9" : "Ctrl + Alt + F9";

    public static IDesktop Desktop() =>
        Windows ? new global::Snowdrift.Windows.WinDesktop() : Mac ? new global::Snowdrift.Mac.MacDesktop() : new global::Snowdrift.Linux.LinuxDesktop();

    // ---- Starting at sign-in, outside Windows

    static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static string StartFile => Mac ? Path.Combine(Home, "Library", "LaunchAgents", "app.snowdrift.Snowdrift.plist")
        : Path.Combine(Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } c ? c : Path.Combine(Home, ".config"), "autostart", "snowdrift.desktop");

    public static bool StartsAtSignIn
    {
        get => File.Exists(StartFile);
        set
        {
            try
            {
                if (!value) { File.Delete(StartFile); return; }
                Directory.CreateDirectory(Path.GetDirectoryName(StartFile)!);
                string exe = Environment.ProcessPath!;
                File.WriteAllText(StartFile, Mac
                    ? $"""
                      <?xml version="1.0" encoding="UTF-8"?>
                      <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
                      <plist version="1.0"><dict>
                        <key>Label</key><string>app.snowdrift.Snowdrift</string>
                        <key>ProgramArguments</key><array><string>{System.Security.SecurityElement.Escape(exe)}</string><string>--tray</string></array>
                        <key>RunAtLoad</key><true/>
                        <key>ProcessType</key><string>Interactive</string>
                      </dict></plist>
                      """
                    : $"[Desktop Entry]\nType=Application\nName=Snowdrift\nExec=\"{exe}\" --tray\nIcon=snowdrift\nX-GNOME-Autostart-enabled=true\n");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write("Start at sign-in: " + e.Message); }
        }
    }

    // ---- Running once, outside Windows: the first copy listens, a second one says "show" and leaves

    static string Door
    {
        get
        {
            // Socket names must be short, and only this user may knock.
            string dir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } r && Directory.Exists(r) ? r : Path.GetTempPath();
            return Path.Combine(dir, "snowdrift.sock");
        }
    }

    /// <summary>False when another copy runs already; it has been asked to show its settings.</summary>
    public static bool First(Action show)
    {
        string door = Door;
        try
        {
            using var knock = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            knock.Connect(new UnixDomainSocketEndPoint(door));
            return false;
        }
        catch (SocketException) { }
        try
        {
            File.Delete(door); // left behind by a copy that was stopped
            var listen = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            listen.Bind(new UnixDomainSocketEndPoint(door));
            File.SetUnixFileMode(door, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            listen.Listen(4);
            new Thread(() => { try { while (true) { listen.Accept().Dispose(); show(); } } catch (SocketException) { } }) { IsBackground = true, Name = "Door" }.Start();
        }
        catch (Exception e) when (e is SocketException or IOException or UnauthorizedAccessException) { Log.Write("Running once: " + e.Message); }
        return true;
    }
}
