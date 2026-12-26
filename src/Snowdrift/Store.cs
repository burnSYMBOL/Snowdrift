using Microsoft.Win32;
using Snowdrift.Core;

namespace Snowdrift;

/// <summary>Where settings live, and starting with Windows.</summary>
static class Store
{
    public const string PortableMark = "portable.txt";
    static readonly string Beside = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;

    /// <summary>With portable.txt beside the program, everything it saves stays beside it too.</summary>
    public static bool Portable { get; } = System.IO.File.Exists(Path.Combine(Beside, PortableMark));

    public static string Folder { get; set; } = Portable ? Path.Combine(Beside, "SnowdriftData")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Snowdrift");
    public static string SettingsFile => Path.Combine(Folder, "settings.json");
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static SnowSettings Load()
    {
        try { return System.IO.File.Exists(SettingsFile) ? SnowSettings.FromJson(System.IO.File.ReadAllText(SettingsFile)) : new(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write("Settings not read: " + e.Message); return new(); }
    }

    public static void Save(SnowSettings s)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            System.IO.File.WriteAllText(SettingsFile + ".new", s.ToJson());
            System.IO.File.Move(SettingsFile + ".new", SettingsFile, true); // never leaves half a file
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write("Settings not saved: " + e.Message); }
    }

    public static bool StartsWithWindows
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return Os.StartsAtSignIn;
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue("Snowdrift") != null;
        }
        set { if (OperatingSystem.IsWindows()) StartWithWindows(value ? Environment.ProcessPath : null); else Os.StartsAtSignIn = value; }
    }

    /// <param name="exe">The program to start at sign-in, or null for none.</param>
    public static void StartWithWindows(string? exe)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (exe != null) k.SetValue("Snowdrift", $"\"{exe}\" --tray"); else k.DeleteValue("Snowdrift", false);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException) { Log.Write("Start with Windows: " + e.Message); }
    }

    /// <summary>If a loose exe was moved, the start entry must point to its new place. Copies never take over from an installed one.</summary>
    public static void RefreshStartEntry()
    {
        if (!OperatingSystem.IsWindows()) { if (Os.StartsAtSignIn) Os.StartsAtSignIn = true; return; }
        if (!Portable && (Installer.RunningInstalled || !Installer.Installed) && StartsWithWindows) StartsWithWindows = true;
    }
}
