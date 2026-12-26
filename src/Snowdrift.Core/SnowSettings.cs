using System.Text.Json;
using System.Text.Json.Serialization;

namespace Snowdrift.Core;

public enum FlakeDesign { Classic, Fern, Lace, Plate, Needle, Compass, Bloom, Crisp, SoftDot, RoundDot, Clump, Sparkle, Star, Heart, Custom,
    RealFlake, Maple, Oak, Birch, Ginkgo, Firefly, Drop,
    // Drawn on windows, never picked as something that falls.
    Bulb, Glow, Snowman, Reindeer, Santa }

/// <summary>What falls (or flies).</summary>
public enum Effect { Snow, Leaves, Fireflies, Rain }
/// <summary>What to show when the real weather is dry.</summary>
public enum DryChoice { Nothing, Season, Snow, Leaves, Fireflies }
public enum LightMode { Steady, Twinkle, Alternate, Chase }
public enum CharacterPlace { Both, OnTop, Inside }
public enum HowOften { Rarely, Sometimes, Often }

/// <summary>The look and movement of one effect. Each effect remembers its own.</summary>
public sealed record Look(List<FlakeDesign> Designs, List<string> Colors, double MinSize, double MaxSize, double Opacity, bool Outline, bool Twinkle,
    int Amount, double Speed, double Wind, double Sway, double Spin, bool Gusts)
{
    public static Look DefaultFor(Effect e) => e switch
    {
        Effect.Leaves => new([FlakeDesign.Maple, FlakeDesign.Oak, FlakeDesign.Birch, FlakeDesign.Ginkgo], ["#D9481C", "#F08A24", "#F2B632", "#A83A24", "#8A9A3A"],
            16, 46, 1, false, false, 42, 62, 25, .9, .6, true),
        Effect.Fireflies => new([FlakeDesign.Firefly], ["#F4FF8A", "#FFE07A"], 26, 72, 1, false, false, 42, 40, 0, .5, 0, false),
        Effect.Rain => new([FlakeDesign.Drop], ["#D8EAFA"], 18, 46, .85, false, false, 420, 420, 30, 0, 0, false),
        _ => new([FlakeDesign.RealFlake], ["#FFFFFF"], 2, 2, 1, true, false, 1100, 80, 10, .45, .3, false),
    };

    public static FlakeDesign[] DesignsFor(Effect e) => e switch
    {
        Effect.Leaves => [FlakeDesign.Maple, FlakeDesign.Oak, FlakeDesign.Birch, FlakeDesign.Ginkgo],
        Effect.Fireflies => [FlakeDesign.Firefly],
        Effect.Rain => [FlakeDesign.Drop],
        _ => [FlakeDesign.RealFlake, .. Enum.GetValues<FlakeDesign>().Where(d => d < FlakeDesign.Custom)],
    };
}


public enum DrawMode { Automatic, Compatible }

/// <summary>Everything the user can change. Saved as JSON; the snow engine only ever sees its own copy.</summary>
public sealed class SnowSettings
{
    // What
    public Effect Effect { get; set; } = Effect.Snow;
    /// <summary>The looks of the effects that aren't showing now.</summary>
    public Dictionary<Effect, Look> Looks { get; set; } = [];
    public bool MatchWeather { get; set; }
    public string PlaceName { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public DryChoice WhenDry { get; set; } = DryChoice.Season;

    // On windows
    public bool Lights { get; set; } = true;
    public LightMode LightMode { get; set; } = LightMode.Twinkle;
    public List<string> LightColors { get; set; } = [.. LightSets[0].Colors];
    public double LightSize { get; set; } = 1;
    public double LightGlow { get; set; } = .7;
    /// <summary>The space between bulbs, as a part of the usual space.</summary>
    public double LightSpacing { get; set; } = 1;
    /// <summary>How tall each bulb is, as a part of its usual height. Its width stays.</summary>
    public double LightHeight { get; set; } = 1;
    /// <summary>How far the wire dips between its hooks. 0 is a straight wire.</summary>
    public double LightDip { get; set; } = 1;
    /// <summary>Free space between the tips of the bulbs and the window below them, in pixels at 100%.</summary>
    public double LightGap { get; set; }
    /// <summary>Hang the lights down over the title bar, also when there's room above the window.</summary>
    public bool LightsInside { get; set; }
    public bool SettleOnWindows { get; set; } = true;
    public List<FlakeDesign> Characters { get; set; } = [FlakeDesign.Snowman, FlakeDesign.Reindeer, FlakeDesign.Santa];
    public CharacterPlace CharacterPlace { get; set; }
    public HowOften CharacterOften { get; set; } = HowOften.Sometimes;
    public double CharacterSize { get; set; } = 96;
    [JsonIgnore] public bool Decorates => Lights || SettleOnWindows || Characters.Count > 0;

    public static readonly (string Name, string[] Colors)[] LightSets =
    [
        ("Classic", ["#FF3B30", "#34D15A", "#2F8BFF", "#FFC62E", "#FF7A1A"]),
        ("Warm white", ["#FFD79A"]),
        ("Ice", ["#CFEBFF", "#5FB4FF"]),
        ("Candy cane", ["#FF3030", "#FFF4F0"]),
        ("Berry", ["#FF5FA2", "#A66BFF", "#5FD4FF"]),
        ("Holly", ["#E8302E", "#25A84F"]),
    ];

    // Where
    public bool OnWallpaper { get; set; } = true;
    public bool OnPrograms { get; set; } = true;
    public bool OnTaskbar { get; set; } = true;
    /// <summary>Device names of screens that get no snow.</summary>
    public List<string> SkippedScreens { get; set; } = [];
    public bool HideInFullScreen { get; set; } = true;
    public bool HideFromCapture { get; set; }

    // Look
    /// <summary>Depth, light and motion blur, like snow in front of a camera.</summary>
    public bool Realistic { get; set; } = true;
    public double MotionBlur { get; set; } = .5;
    public List<FlakeDesign> Designs { get; set; } = [FlakeDesign.RealFlake];
    public string? CustomImage { get; set; }
    public List<string> Colors { get; set; } = ["#FFFFFF"];
    public double MinSize { get; set; } = 2;
    public double MaxSize { get; set; } = 2;
    public double Opacity { get; set; } = 1;
    public bool Outline { get; set; } = true;
    public bool Twinkle { get; set; }

    // Motion
    public int Amount { get; set; } = 1100;
    public double Speed { get; set; } = 80;
    public double Wind { get; set; } = 10;
    public double Sway { get; set; } = 0.45;
    public double Spin { get; set; } = 0.3;
    public bool Gusts { get; set; }
    public bool AvoidMouse { get; set; }
    public bool PileUp { get; set; }
    public double PileHeight { get; set; } = 36;

    // Program
    /// <summary>Which version of Snowdrift wrote this, so better defaults can reach settings that were never changed.</summary>
    public int Version { get; set; }
    /// <summary>The user's own quick looks.</summary>
    public List<SavedLook> MyLooks { get; set; } = [];
    public int Fps { get; set; } = 30;
    public DrawMode Drawing { get; set; } = DrawMode.Automatic;
    public bool Hotkey { get; set; } = true;

    public SnowSettings Copy() => FromJson(ToJson());
    public string ToJson() { Version = Newest; return JsonSerializer.Serialize(this, SettingsJson.Default.SnowSettings); }

    const int Newest = 4;

    /// <summary>Never throws: a damaged or hand-edited file gives usable settings.</summary>
    public static SnowSettings FromJson(string text)
    {
        SnowSettings s;
        try { s = JsonSerializer.Deserialize(text, SettingsJson.Default.SnowSettings) ?? new(); }
        catch (Exception e) when (e is JsonException or NotSupportedException) { s = new(); }
        s.Update();
        s.Clean();
        return s;
    }

    /// <summary>Settings from an older version that still have an old default get the new one. What the user chose stays.</summary>
    void Update()
    {
        if (Version >= Newest) return;
        if (Version < 3 && Fps == 60) Fps = 30; // half the work, and falling snow looks the same
        // 3.0 had 2 to 6, and the versions before it larger ones.
        bool Old(double min, double max) => Version < 3 ? (min, max) is (8, 34) or (5, 74) or (5, 64) : (min, max) is (2, 6);
        if (Effect == Effect.Snow && Old(MinSize, MaxSize)) (MinSize, MaxSize) = (2, 2);
        if (Looks != null && Looks.TryGetValue(Effect.Snow, out var l) && l != null && Old(l.MinSize, l.MaxSize))
            Looks[Effect.Snow] = l with { MinSize = 2, MaxSize = 2 };
        Version = Newest;
    }

    /// <summary>Keeps today's look under a name. The same name again replaces it.</summary>
    public void SaveLook(string name)
    {
        name = name.Trim();
        if (name.Length > 40) name = name[..40].Trim();
        if (name == "") return;
        var copy = Copy();
        copy.MyLooks = []; copy.Looks = [];
        var look = new SavedLook(name, copy);
        int at = MyLooks.FindIndex(l => string.Equals(l.Name, name, StringComparison.CurrentCultureIgnoreCase));
        if (at >= 0) MyLooks[at] = look; else MyLooks.Add(look);
    }

    /// <summary>Brings a saved look back: what falls, how it moves, and what happens on windows. Never where it's shown or the program options.</summary>
    public void UseSaved(SavedLook saved)
    {
        var o = saved.Settings.Copy();
        SwitchTo(o.Effect);
        UseLook(o.GrabLook());
        (MatchWeather, Realistic, MotionBlur, CustomImage, AvoidMouse) = (o.MatchWeather && PlaceName != "", o.Realistic, o.MotionBlur, o.CustomImage ?? CustomImage, o.AvoidMouse);
        (Lights, LightMode, LightColors, LightSize, LightGlow, LightsInside) = (o.Lights, o.LightMode, o.LightColors, o.LightSize, o.LightGlow, o.LightsInside);
        (LightSpacing, LightHeight, LightDip, LightGap) = (o.LightSpacing, o.LightHeight, o.LightDip, o.LightGap);
        (SettleOnWindows, PileUp, PileHeight) = (o.SettleOnWindows, o.PileUp, o.PileHeight);
        (Characters, CharacterPlace, CharacterOften, CharacterSize) = (o.Characters, o.CharacterPlace, o.CharacterOften, o.CharacterSize);
        Clean();
    }

    public Look GrabLook() => new([.. Designs], [.. Colors], MinSize, MaxSize, Opacity, Outline, Twinkle, Amount, Speed, Wind, Sway, Spin, Gusts);

    public void UseLook(Look l)
    {
        (Designs, Colors, MinSize, MaxSize, Opacity, Outline, Twinkle) = ([.. l.Designs ?? []], [.. l.Colors ?? []], l.MinSize, l.MaxSize, l.Opacity, l.Outline, l.Twinkle);
        (Amount, Speed, Wind, Sway, Spin, Gusts) = (l.Amount, l.Speed, l.Wind, l.Sway, l.Spin, l.Gusts);
    }

    /// <summary>Changes what falls, and brings back the look that effect had last time.</summary>
    public void SwitchTo(Effect e)
    {
        if (e == Effect) return;
        Looks[Effect] = GrabLook();
        Effect = e;
        UseLook(Looks.Remove(e, out var l) && l != null ? l : Look.DefaultFor(e));
        Clean();
    }

    public void Clean()
    {
        if (!Enum.IsDefined(Effect)) Effect = Effect.Snow;
        Looks ??= [];
        MyLooks = (MyLooks ?? []).Where(l => l is { Name.Length: > 0, Settings: not null }).ToList();
        foreach (var l in MyLooks) { l.Settings.MyLooks = []; l.Settings.Clean(); }
        PlaceName ??= "";
        Latitude = Within(Latitude, -90, 90);
        Longitude = Within(Longitude, -180, 180);
        LightColors = (LightColors ?? []).Where(c => SkiaSharp.SKColor.TryParse(c, out _)).ToList();
        if (LightColors.Count == 0) LightColors = [.. LightSets[0].Colors];
        LightSize = Within(LightSize, .5, 2.5);
        LightGlow = Within(LightGlow, 0, 1);
        LightSpacing = Within(LightSpacing, .5, 4);
        LightHeight = Within(LightHeight, .4, 2);
        LightDip = Within(LightDip, 0, 2);
        LightGap = Within(LightGap, 0, 40);
        Characters = (Characters ?? []).Where(c => c is FlakeDesign.Snowman or FlakeDesign.Reindeer or FlakeDesign.Santa).Distinct().ToList();
        CharacterSize = Within(CharacterSize, 40, 220);
        MotionBlur = Within(MotionBlur, 0, 1);
        var allowed = Look.DesignsFor(Effect);
        SkippedScreens ??= [];
        Designs = (Designs ?? []).Where(d => allowed.Contains(d) || d == FlakeDesign.Custom && Effect == Effect.Snow && CustomImage != null).Distinct().ToList();
        if (Designs.Count == 0) Designs.AddRange(Look.DefaultFor(Effect).Designs);
        Colors = (Colors ?? []).Where(c => SkiaSharp.SKColor.TryParse(c, out _)).ToList();
        if (Colors.Count == 0) Colors.Add("#FFFFFF");
        MinSize = Within(MinSize, 2, 200);
        MaxSize = Within(MaxSize, MinSize, 200);
        Opacity = Within(Opacity, 0.05, 1);
        Amount = Math.Clamp(Amount, 0, 3000);
        Speed = Within(Speed, 5, 800);
        Wind = Within(Wind, -400, 400);
        Sway = Within(Sway, 0, 1);
        Spin = Within(Spin, 0, 1);
        PileHeight = Within(PileHeight, 5, 200);
        Fps = Math.Clamp(Fps, 15, 240);
    }

    static double Within(double v, double lo, double hi) => double.IsFinite(v) ? Math.Clamp(v, lo, hi) : lo;
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(SnowSettings))]
sealed partial class SettingsJson : JsonSerializerContext;

/// <summary>A look the user saved.</summary>
public sealed record SavedLook(string Name, SnowSettings Settings);

/// <summary>One-click looks. They change the look and motion only, never where snow is shown or the program options.</summary>
public sealed record Preset(string Name, Action<SnowSettings> Apply)
{
    public static readonly Preset[] All =
    [
        new("Real snow", s =>
        {
            Set(s, [FlakeDesign.RealFlake], ["#FFFFFF"], 2, 2, 1, 1100, 80, 10, .45, .3);
            s.Realistic = true; s.MotionBlur = .5;
        }),
        new("Classic", s => Set(s, [FlakeDesign.Classic, FlakeDesign.Fern, FlakeDesign.Lace, FlakeDesign.SoftDot], ["#FFFFFF"], 8, 34, .9, 160, 70, 0, .5, .4)),
        new("Gentle", s => Set(s, [FlakeDesign.SoftDot, FlakeDesign.Clump], ["#FFFFFF"], 4, 16, .8, 110, 38, 6, .7, .1)),
        new("Blizzard", s => Set(s, [FlakeDesign.SoftDot, FlakeDesign.RoundDot, FlakeDesign.Clump], ["#FFFFFF"], 3, 15, .85, 900, 330, 240, .3, .3, gusts: true)),
        new("Big crystals", s => Set(s, [FlakeDesign.Fern, FlakeDesign.Lace, FlakeDesign.Plate, FlakeDesign.Bloom], ["#FFFFFF", "#CFEBFF"], 40, 120, .85, 38, 45, 0, .6, .3)),
        new("Golden night", s => Set(s, [FlakeDesign.Sparkle, FlakeDesign.Star, FlakeDesign.Compass], ["#FFD66B", "#FFF1C2", "#FFB84D"], 6, 26, .95, 130, 45, 0, .5, .5, twinkle: true)),
        new("Color party", s => Set(s, [FlakeDesign.Classic, FlakeDesign.Crisp, FlakeDesign.Heart, FlakeDesign.Star], ["#FF7AA8", "#FFD66B", "#7CE0A3", "#6FC3FF", "#B79BFF"], 12, 38, .95, 130, 75, 0, .6, .7)),
    ];

    static void Set(SnowSettings s, FlakeDesign[] d, string[] c, double min, double max, double op, int amount, double speed,
        double wind, double sway, double spin, bool gusts = false, bool twinkle = false)
    {
        s.SwitchTo(Effect.Snow); s.MatchWeather = false; s.Realistic = false; s.Outline = true;
        s.Designs = [.. d]; s.Colors = [.. c]; s.MinSize = min; s.MaxSize = max; s.Opacity = op; s.Amount = amount;
        s.Speed = speed; s.Wind = wind; s.Sway = sway; s.Spin = spin; s.Gusts = gusts; s.Twinkle = twinkle;
    }
}
