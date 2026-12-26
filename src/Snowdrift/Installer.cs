using System.Diagnostics;
using Microsoft.Win32;

namespace Snowdrift;

/// <summary>Installs for the signed-in user only, so no administrator rights are needed.</summary>
static class Installer
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Snowdrift";
    public const string QuitName = "Snowdrift.Quit", MutexName = "Snowdrift.OnlyOne";
    static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Snowdrift");
    public static string Exe => Path.Combine(Folder, "Snowdrift.exe");
    static string StartLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Snowdrift.lnk");
    public static string DesktopLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Snowdrift.lnk");

    public static bool Installed => File.Exists(Exe);
    public static bool RunningInstalled => string.Equals(Environment.ProcessPath, Exe, StringComparison.OrdinalIgnoreCase);
    public static string Version => typeof(Installer).Assembly.GetName().Version?.ToString(3) ?? "";

    /// <summary>Asks a running Snowdrift to quit. False if one is still running after a few seconds.</summary>
    public static bool StopRunning()
    {
        if (EventWaitHandle.TryOpenExisting(QuitName, out var quit)) using (quit) quit.Set();
        for (int i = 0; i < 25; i++)
        {
            if (!Mutex.TryOpenExisting(MutexName, out var m)) { Thread.Sleep(300); return true; } // a moment for its file to be released
            m.Dispose();
            Thread.Sleep(200);
        }
        return false;
    }

    /// <summary>Throws with a readable message when something can't be written.</summary>
    public static void Install(bool startWithWindows, bool desktopLink)
    {
        Directory.CreateDirectory(Folder);
        Copy(Exe);
        using (var k = Registry.CurrentUser.CreateSubKey(Key))
        {
            k.SetValue("DisplayName", "Snowdrift");
            k.SetValue("DisplayVersion", Version);
            k.SetValue("DisplayIcon", Exe);
            k.SetValue("Publisher", "Snowdrift");
            k.SetValue("InstallLocation", Folder);
            k.SetValue("UninstallString", $"\"{Exe}\" --uninstall");
            k.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024), RegistryValueKind.DWord);
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        Store.StartWithWindows(startWithWindows ? Exe : null);
        // Some PCs block the script host that makes shortcuts. The program works without them.
        try
        {
            Link(StartLink);
            if (desktopLink) Link(DesktopLink); else if (File.Exists(DesktopLink)) File.Delete(DesktopLink);
        }
        catch (Exception e) { Log.Write("Shortcuts: " + e.Message); }
        Log.Write($"Installed {Version} in {Folder}");
    }

    /// <summary>Writes a copy that keeps its settings beside itself.</summary>
    public static string MakePortable(string where)
    {
        string dir = Path.Combine(where, "Snowdrift Portable"), exe = Path.Combine(dir, "Snowdrift.exe");
        Directory.CreateDirectory(dir);
        Copy(exe);
        File.WriteAllText(Path.Combine(dir, Store.PortableMark), "Snowdrift keeps its settings in this folder (SnowdriftData) while this file is here.\r\n");
        return exe;
    }

    static void Copy(string to)
    {
        if (string.Equals(Environment.ProcessPath, to, StringComparison.OrdinalIgnoreCase)) return;
        // Written as a new file, the way installers do. You already approved this program when you opened it.
        using (var from = File.OpenRead(Environment.ProcessPath!))
        using (var file = File.Create(to + ".new")) from.CopyTo(file);
        for (int i = 0; ; i++)
        {
            // The old copy stays locked for a moment after it quits, or while it's being scanned.
            try { File.Move(to + ".new", to, true); return; }
            catch (Exception e) when (i < 20 && (e is IOException or UnauthorizedAccessException)) { Thread.Sleep(400); }
        }
    }

    static void Link(string path)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!)!;
        dynamic link = shell.CreateShortcut(path);
        link.TargetPath = Exe;
        link.WorkingDirectory = Folder;
        link.Description = "Snow, lights and visitors for your screen";
        link.Save();
    }

    public static void Uninstall(bool settingsToo)
    {
        Store.StartWithWindows(null);
        foreach (var l in new[] { StartLink, DesktopLink }) if (File.Exists(l)) File.Delete(l);
        Registry.CurrentUser.DeleteSubKeyTree(Key, false);
        if (settingsToo && !Store.Portable)
        {
            foreach (var f in new[] { Store.SettingsFile, Log.Path }) if (File.Exists(f)) File.Delete(f);
            if (Directory.Exists(Store.Folder) && !Directory.EnumerateFileSystemEntries(Store.Folder).Any()) Directory.Delete(Store.Folder);
        }
        if (!Installed) return;
        // A running program can't delete itself, so a small command keeps trying until it has ended. rmdir without /s only removes an empty folder.
        Process.Start(new ProcessStartInfo("cmd.exe", $"/d /c \"(for /l %i in (1,1,20) do if exist \"{Exe}\" (ping -n 2 127.0.0.1 >nul & del /q \"{Exe}\")) & rmdir \"{Folder}\"\"")
        { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
    }
}
