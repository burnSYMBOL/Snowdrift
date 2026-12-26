using SkiaSharp;
using Snowdrift.Core;

namespace Checks;

/// <summary>Makes the moving pictures for the README with the program's own drawing code: raw 960x540 BGRA frames, 20 a second.</summary>
static class Movie
{
    public static int Make(string name, string file)
    {
        var s = new SnowSettings { CharacterOften = HowOften.Often, CharacterSize = 104 };
        if (name == "leaves") { s.SwitchTo(Effect.Leaves); s.Amount = 70; s.PileUp = true; }
        else if (name == "fireflies") { s.SwitchTo(Effect.Fireflies); s.Lights = false; s.Characters = []; }
        else { Preset.All[0].Apply(s); s.MinSize = 2.7; s.MaxSize = 8; } // larger than the default, to show in a small movie
        const int w = 960, h = 540;
        const float k = .7f;
        var screen = new Box(0, 0, w, h);
        SceneWindow[] wins = [new(1, new(400, 227, 480, 280), true, true), new(2, new(73, 100, 440, 293), true, true)];
        var scene = new SnowScene(12);
        for (int i = 0; i < 60 * 50; i++) scene.Step(s, 1 / 60f, w, h, k, h, null, wins);
        using var atlas = new Atlas(); atlas.Use(s);
        using var back = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var c = new SKCanvas(back)) { Wallpaper.Draw(c, w, h, s.Effect); c.Scale(2 / 3f); foreach (var b in wins.Reverse()) Wallpaper.Window(c, new(b.Box.X * 3 / 2, b.Box.Y * 3 / 2, b.Box.W * 3 / 2, b.Box.H * 3 / 2), b.Id == 1); }
        using var full = new SKBitmap(back.Info);
        using var canvas = new SKCanvas(full);
        using var painter = new SkiaPainter(atlas);
        using var output = File.Create(file);
        for (int f = 0; f < 120; f++)
        {
            for (int j = 0; j < 3; j++) scene.Step(s, 1 / 60f, w, h, k, h, null, wins);
            canvas.DrawBitmap(back, 0, 0);
            painter.Draw(canvas, p => scene.Draw(p, s, screen, screen, k, h, [], SnowScene.ColorsOf(s), true));
            canvas.Flush();
            output.Write(full.GetPixelSpan());
        }
        return 0;
    }
}
