using Snowdrift.Core;

namespace Snowdrift;

/// <summary>Looks at the weather every 15 minutes while "Match my weather" is on.</summary>
sealed class WeatherWatch
{
    Weather? _now;
    long _at;
    (double, double) _where;
    CancellationTokenSource? _running;
    public string Words { get; private set; } = "";
    /// <summary>Raised on any thread when there's news.</summary>
    public event Action? Changed;

    /// <summary>What the snow should use: the user's settings, or those with the weather in them.</summary>
    public SnowSettings Apply(SnowSettings s)
    {
        if (!s.MatchWeather || s.PlaceName == "") { _running?.Cancel(); _running = null; return s; }
        var where = (s.Latitude, s.Longitude);
        if (_running == null || where != _where)
        {
            _running?.Cancel();
            if (where != _where) _now = null;
            _where = where;
            _running = new();
            _ = Watch(where, _running.Token);
        }
        return _now?.Into(s, DateTime.Now) ?? s;
    }

    async Task Watch((double Lat, double Lon) where, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            bool ok = false;
            try
            {
                var w = await Weather.Now(where.Lat, where.Lon);
                if (stop.IsCancellationRequested) return;
                _now = w;
                _at = Environment.TickCount64;
                Words = $"Now {w.Words}, {w.Temperature:0} °C ({w.Temperature * 9 / 5 + 32:0} °F), wind {w.WindKmh:0} km/h";
                ok = true;
            }
            catch (Exception e)
            {
                Log.Write("Weather: " + e.Message);
                if (stop.IsCancellationRequested) return;
                if (Environment.TickCount64 - _at > 3 * 3600_000) _now = null; // too old to be true
                Words = "The weather can't be reached right now. Trying again soon.";
            }
            Changed?.Invoke();
            try { await Task.Delay(TimeSpan.FromMinutes(ok ? 15 : 2), stop); } catch (OperationCanceledException) { return; }
        }
    }
}
