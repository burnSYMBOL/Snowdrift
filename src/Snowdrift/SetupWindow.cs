using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Snowdrift.Core;
using static Snowdrift.Ui;

namespace Snowdrift;

/// <summary>The window for installing, making a portable copy, and uninstalling.</summary>
sealed class SetupWindow : Window
{
    readonly TextBlock _problem = Text("", 13, false, Brush.Parse("#FFC2B8"));

    public SetupWindow(bool uninstall)
    {
        Title = uninstall ? "Uninstall Snowdrift by burnSYMBOL.com" : "Install Snowdrift by burnSYMBOL.com";
        Width = 560; SizeToContent = SizeToContent.Height; CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Night);
        var preview = new Preview(new SnowSettings { Realistic = true, Designs = [FlakeDesign.RealFlake], MinSize = 3, Amount = 420, CharacterSize = 60, CharacterOften = HowOften.Often }) { Height = 190 };
        Opened += (_, _) => preview.Run(true);
        Closed += (_, _) => { preview.Run(false); (Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IControlledApplicationLifetime)?.Shutdown(); };
        _problem.IsVisible = false;
        var body = new StackPanel { Margin = new(28, 22, 28, 26), Spacing = 16 };
        body.Children.AddRange(uninstall ? Remove() : Add());
        body.Children.Add(_problem);
        body.Children.Add(Brand(18));
        Content = new StackPanel { Children = { preview, body } };
    }

    static Button Big(string text, bool main) => new()
    {
        Content = text, MinHeight = 44, Padding = new(20, 0), CornerRadius = new(8), VerticalContentAlignment = VerticalAlignment.Center,
        Background = main ? Brush.Parse("#2F7CC4") : Brush.Parse("#2A3650"),
    };

    /// <summary>Quits a running copy, then does the work, without freezing the window.</summary>
    async Task Try(Button button, bool stop, Action work, Action after)
    {
        button.IsEnabled = false;
        _problem.IsVisible = false;
        try
        {
            if (stop && !await Task.Run(Installer.StopRunning))
            {
                _problem.Text = "Snowdrift is still running. Click the snowflake by the clock, choose Quit, then try again.";
                _problem.IsVisible = true;
            }
            else
            {
                work();
                try { after(); } catch (Exception e) { Log.Write("Opening: " + e.Message); } // it's done; it just didn't open by itself
                Close();
            }
        }
        catch (Exception e)
        {
            Log.Write("Setup: " + e);
            _problem.Text = "That didn't work: " + e.Message;
            _problem.IsVisible = true;
        }
        button.IsEnabled = true;
    }

    Control[] Add()
    {
        bool update = OperatingSystem.IsWindows() && Installer.Installed, start = !update || Store.StartsWithWindows, desktop = update && File.Exists(Installer.DesktopLink);
        var install = Big(update ? "Update" : "Install", true);
        install.Click += (_, _) => _ = Try(install, true, () => Installer.Install(start, desktop),
            () => Process.Start(new ProcessStartInfo(Installer.Exe) { UseShellExecute = true }));
        var portable = Big("Make a portable copy…", false);
        portable.Click += async (_, _) =>
        {
            var folder = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Where should the portable copy go? A USB stick works too." });
            if (folder.Count == 0 || folder[0].TryGetLocalPath() is not { } path) return;
            string exe = "";
            await Try(portable, false, () => exe = Installer.MakePortable(path),
                () => Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{exe}\"") { UseShellExecute = true }));
        };
        return
        [
            Text(update ? $"Update Snowdrift to {Installer.Version}" : $"Install Snowdrift {Installer.Version}", 22, true),
            Text("Installs for you only and needs no administrator. You can remove it in Windows Settings > Apps.", 14, false, Quiet),
            Switch("Start with Windows", null, start, v => start = v).Row,
            Switch("Shortcut on the desktop", null, desktop, v => desktop = v).Row,
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { install, portable } },
            Text("A portable copy installs nothing and keeps its settings in its own folder.", 12.5, false, Quiet),
        ];
    }

    Control[] Remove()
    {
        bool settings = false;
        var go = Big("Uninstall", true);
        go.Click += (_, _) => _ = Try(go, true, () => Installer.Uninstall(settings), () => { });
        var keep = Big("Keep it", false);
        keep.Click += (_, _) => Close();
        return
        [
            Text("Uninstall Snowdrift?", 22, true),
            Text("This removes the program and its shortcuts.", 14, false, Quiet),
            Switch("Also delete my settings", null, false, v => settings = v).Row,
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { go, keep } },
        ];
    }
}
