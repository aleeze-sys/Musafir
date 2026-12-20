using System.Net.Http.Json;
using Microsoft.Extensions.Caching.Memory;
using System.Text.Json.Serialization;
using musafir.Models;

namespace musafir.Services;

public sealed class RoadRoutingService
{
    private readonly HttpClient _http;
    private readonly ILogger<RoadRoutingService> _logger;
    private readonly IMemoryCache _cache;
    private static readonly SemaphoreSlim RequestGate = new(1, 1);
    private static DateTime _lastRequestUtc = DateTime.MinValue;
    public RoadRoutingService(HttpClient http, ILogger<RoadRoutingService> logger, IMemoryCache cache)
    {
        _http = http; _logger = logger; _cache = cache;
        _http.BaseAddress ??= new Uri("https://router.project-osrm.org/");
        _http.Timeout = TimeSpan.FromSeconds(25);
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("MusafirPakistanTripPlanner/1.0 (educational project)");
    }

    public async Task<IReadOnlyList<RoadLegResult>> GetRouteAsync(IReadOnlyList<(string Name, double Latitude, double Longitude)> points, CancellationToken ct = default)
    {
        var result = new List<RoadLegResult>();
        for (var i = 0; i < points.Count - 1; i++)
        {
            var a = points[i]; var b = points[i + 1];
            var cacheKey = $"osrm:{a.Latitude:F5}:{a.Longitude:F5}:{b.Latitude:F5}:{b.Longitude:F5}";
            if (_cache.TryGetValue(cacheKey, out RoadLegResult? cached) && cached != null)
            {
                result.Add(cached with { From = a.Name, To = b.Name });
                continue;
            }
            var url = $"route/v1/driving/{a.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)},{a.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)};{b.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)},{b.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}?overview=false&steps=false";
            try
            {
                await RequestGate.WaitAsync(ct);
                try
                {
                    var wait = TimeSpan.FromMilliseconds(1100) - (DateTime.UtcNow - _lastRequestUtc);
                    if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
                    using var response = await _http.GetAsync(url, ct);
                    _lastRequestUtc = DateTime.UtcNow;
                    response.EnsureSuccessStatusCode();
                    var data = await response.Content.ReadFromJsonAsync<OsrmResponse>(cancellationToken: ct);
                    var route = data?.Routes?.FirstOrDefault();
                    if (data?.Code != "Ok" || route == null) throw new InvalidOperationException("No drivable route was returned for this leg.");
                    var live = new RoadLegResult(a.Name, b.Name, Math.Round(route.Distance / 1000d, 1), Math.Round(route.Duration / 3600d, 2), "OSRM road-network route");
                    _cache.Set(cacheKey, live, TimeSpan.FromHours(12));
                    result.Add(live);
                }
                finally { RequestGate.Release(); }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
            {
                _logger.LogWarning(ex, "OSRM route unavailable for {From} to {To}", a.Name, b.Name);
                var km = HaversineKm(a.Latitude, a.Longitude, b.Latitude, b.Longitude) * 1.25;
                result.Add(new RoadLegResult(a.Name, b.Name, Math.Round(km, 1), Math.Round(km / 45d, 2), "Fallback estimate; live road routing unavailable"));
            }
        }
        return result;
    }

    private static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        static double R(double x) => x * Math.PI / 180d;
        var dLat = R(lat2 - lat1); var dLon = R(lon2 - lon1);
        var a = Math.Pow(Math.Sin(dLat / 2), 2) + Math.Cos(R(lat1)) * Math.Cos(R(lat2)) * Math.Pow(Math.Sin(dLon / 2), 2);
        return 6371d * 2d * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }
    private sealed class OsrmResponse { public string? Code { get; set; } public List<OsrmRoute>? Routes { get; set; } }
    private sealed class OsrmRoute { public double Distance { get; set; } public double Duration { get; set; } }
}

public sealed record RoadLegResult(string From, string To, double DistanceKm, double DurationHours, string Source);
