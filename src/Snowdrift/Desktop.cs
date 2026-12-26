using SkiaSharp;
using Snowdrift.Core;

namespace Snowdrift;

/// <param name="Bounds">In that screen's own pixels.</param>
sealed record ScreenInfo(string Id, Box Bounds, float Scale, bool Primary);

/// <summary>What's on one screen now. All boxes are pixels from that screen's top left corner.</summary>
/// <param name="Roof">The bottom of a bar along the top of the screen.</param>
/// <param name="Solid">Windows, front to back, that hide what's behind them.</param>
sealed record View(IReadOnlyList<Box> Programs, IReadOnlyList<Box> Solid, IReadOnlyList<SceneWindow> Windows, Box Taskbar, bool FullScreen, int Roof = 0);

/// <summary>Everything the snow needs from Windows, macOS or Linux. Used from the snow thread only.</summary>
interface IDesktop : IDisposable
{
    List<ScreenInfo> Screens();
    /// <summary>Looks at the program windows, as cheaply as it can. True when something changed.</summary>
    bool Look();
    View On(ScreenInfo screen);
    /// <summary>The mouse, in pixels from the screen's corner.</summary>
    (float X, float Y)? Mouse(ScreenInfo screen);
    /// <summary>Gets the graphics card ready. Throws when that can't be done.</summary>
    IGpu OpenGpu(Atlas atlas);
    /// <summary>A click-through window. Without a graphics card it draws with the processor.</summary>
    IOverlay Open(ScreenInfo screen, Box place, bool top, IGpu? gpu, Atlas atlas);
    void Hotkey(bool on);
    event Action? HotkeyPressed;
    /// <summary>Sleeps this many seconds, and does the housekeeping the system asks for.</summary>
    void Wait(double seconds, bool forFrame);
}

interface IGpu : IDisposable
{
    string Name { get; }
    /// <summary>Draws a batch into a picture, to test that this graphics card works.</summary>
    SKBitmap Shot(Batch batch, int width, int height);
}

interface IOverlay : IDisposable
{
    Box Place { get; }
    /// <summary>False when the system took it away and it must be made again.</summary>
    bool Alive { get; }
    void Move(Box place);
    void Show(bool on);
    void KeepOrder();
    void HideFromCapture(bool on);
    void Draw(Batch batch);
}
