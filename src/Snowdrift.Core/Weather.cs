using System.Globalization;
using System.Text.Json;

namespace Snowdrift.Core;

public sealed record Place(string Name, double Latitude, double Longitude);

/// <summary>The weather outside, from open-meteo.com (free, no account). Only the chosen town's position is sent.</summary>
public sealed record Weather(double Temperature, bool Day, int Code, double WindKmh, double WindFrom)
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public static async Task<List<Place>> Find(string town)
    {
        string json = await Http.GetStringAsync("https://geocoding-api.open-meteo.com/v1/search?count=6&name=" + Uri.EscapeDataString(town.Trim()));
        return ParsePlaces(json);
    }

    public static List<Place> ParsePlaces(string json)
    {
        using var d = JsonDocument.Parse(json);
        if (!d.RootElement.TryGetProperty("results", out var all)) return [];
        string Get(JsonElement e, string n) => e.TryGetProperty(n, out var v) ? v.GetString() ?? "" : "";
        return all.EnumerateArray().Select(e => new Place(string.Join(", ", new[] { Get(e, "name"), Get(e, "admin1"), Get(e, "country") }.Where(t => t != "").Distinct()),
            e.GetProperty("latitude").GetDouble(), e.GetProperty("longitude").GetDouble())).ToList();
    }

    public static async Task<Weather> Now(double latitude, double longitude)
    {
        // Two decimals is about a kilometre: plenty for weather.
        string At(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        return Parse(await Http.GetStringAsync($"https://api.open-meteo.com/v1/forecast?latitude={At(latitude)}&longitude={At(longitude)}&current=temperature_2m,is_day,weather_code,wind_speed_10m,wind_direction_10m"));
    }

    public static Weather Parse(string json)
    {
        using var d = JsonDocument.Parse(json);
        var c = d.RootElement.GetProperty("current");
        double N(string n) => c.GetProperty(n).GetDouble();
        return new(N("temperature_2m"), N("is_day") > 0, (int)N("weather_code"), N("wind_speed_10m"), N("wind_direction_10m"));
    }

    /// <summary>What falls now, and how heavily (1 = normal). Null when it's dry.</summary>
    public (Effect Effect, double Strength)? Falling => Code switch
    {
        71 or 77 or 85 => (Effect.Snow, .6),
        73 => (Effect.Snow, 1),
        75 or 86 => (Effect.Snow, 2),
        51 or 56 => (Effect.Rain, .25),
        53 or 61 or 66 or 80 => (Effect.Rain, .5),
        55 or 57 or 63 or 81 => (Effect.Rain, 1),
        65 or 67 or 82 or >= 95 => (Effect.Rain, 2),
        _ => null,
    };

    public string Words => Code switch
    {
        0 => Day ? "sunny" : "clear night", 1 or 2 => "partly cloudy", 3 => "cloudy", 45 or 48 => "fog",
        >= 51 and <= 57 => "drizzle", 61 or 66 or 80 => "light rain", 63 or 81 => "rain", 65 or 67 or 82 => "heavy rain",
        71 or 77 or 85 => "light snow", 73 => "snow", 75 or 86 => "heavy snow", >= 95 => "thunderstorm", _ => "dry",
    };

    /// <summary>The user's settings with the real weather put into them. Each effect keeps the look the user gave it.</summary>
    public SnowSettings Into(SnowSettings s, DateTime date)
    {
        var r = s.Copy();
        double strength = 1;
        Effect? show;
        if (Falling is { } f) (show, strength) = (f.Effect, f.Strength);
        else show = s.WhenDry switch
        {
            DryChoice.Snow => Effect.Snow, DryChoice.Leaves => Effect.Leaves, DryChoice.Fireflies => Effect.Fireflies,
            DryChoice.Season => Season(date, s.Latitude), _ => null,
        };
        if (show is not { } e) { r.Amount = 0; return r; }
        r.SwitchTo(e);
        r.Amount = (int)(r.Amount * strength);
        // Wind is reported as where it comes from; the screen looks north, so west wind blows to the right.
        if (e != Effect.Fireflies) r.Wind = -Math.Sin(WindFrom * Math.PI / 180) * WindKmh * 5;
        r.Clean();
        return r;
    }

    Effect? Season(DateTime date, double latitude)
    {
        int month = latitude < 0 ? (date.Month + 5) % 12 + 1 : date.Month;
        if (month is >= 9 and <= 11) return Effect.Leaves;
        return month is >= 5 and <= 8 && !Day && Temperature > 12 ? Effect.Fireflies : null;
    }
}
