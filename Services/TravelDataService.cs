using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using musafir.Models;

namespace musafir.Services;

public sealed class TravelDataService
{
    private readonly IHttpClientFactory _clients;
    private readonly IMemoryCache _cache;
    private readonly ILogger<TravelDataService> _logger;
    public TravelDataService(IHttpClientFactory clients, IMemoryCache cache, ILogger<TravelDataService> logger)
    { _clients = clients; _cache = cache; _logger = logger; }

    public async Task<WeatherInfo?> GetWeatherAsync(City city, CancellationToken ct = default)
    {
        var key = $"weather:{city.Id}:{DateTime.UtcNow:yyyyMMddHH}";
        if (_cache.TryGetValue(key, out WeatherInfo? cached)) return cached;
        var url = $"https://api.open-meteo.com/v1/forecast?latitude={city.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}&longitude={city.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}&current=temperature_2m,relative_humidity_2m,apparent_temperature,precipitation,weather_code,wind_speed_10m&daily=temperature_2m_max,temperature_2m_min,precipitation_probability_max&timezone=Asia%2FKarachi&forecast_days=5";
        try
        {
            var data = await _clients.CreateClient().GetFromJsonAsync<JsonElement>(url, ct);
            var current = data.GetProperty("current"); var daily = data.GetProperty("daily");
            var weather = new WeatherInfo(city.Name, current.GetProperty("temperature_2m").GetDouble(), current.GetProperty("apparent_temperature").GetDouble(), current.GetProperty("relative_humidity_2m").GetInt32(), current.GetProperty("precipitation").GetDouble(), current.GetProperty("wind_speed_10m").GetDouble(), CodeDescription(current.GetProperty("weather_code").GetInt32()), daily.GetProperty("time").EnumerateArray().Select(x => x.GetString()!).ToList(), daily.GetProperty("temperature_2m_max").EnumerateArray().Select(x => x.GetDouble()).ToList(), daily.GetProperty("temperature_2m_min").EnumerateArray().Select(x => x.GetDouble()).ToList(), daily.GetProperty("precipitation_probability_max").EnumerateArray().Select(x => x.GetInt32()).ToList());
            _cache.Set(key, weather, TimeSpan.FromMinutes(45)); return weather;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or KeyNotFoundException or InvalidOperationException or JsonException)
        { _logger.LogWarning(ex, "Weather API failed for {City}", city.Name); return null; }
    }

    public async Task<IReadOnlyList<NearbyPlace>> GetNearbyAsync(City city, CancellationToken ct = default)
    {
        var key = $"nearby:{city.Id}";
        if (_cache.TryGetValue(key, out IReadOnlyList<NearbyPlace>? cached) && cached != null) return cached;
        // Small, city-centred query. Cache results for a day to respect public Overpass capacity.
        var query = $"[out:json][timeout:20];(node(around:6000,{city.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)},{city.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)})[tourism];way(around:6000,{city.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)},{city.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)})[tourism];node(around:6000,{city.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)},{city.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)})[amenity~'restaurant|cafe|hospital|bus_station'];way(around:6000,{city.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)},{city.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)})[amenity~'restaurant|cafe|hospital|bus_station'];);out center tags;";
        try
        {
            using var content = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("data", query) });
            using var response = await _clients.CreateClient("overpass").PostAsync("https://overpass-api.de/api/interpreter", content, ct);
            response.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var places = new List<NearbyPlace>();
            foreach (var item in doc.RootElement.GetProperty("elements").EnumerateArray())
            {
                if (!item.TryGetProperty("tags", out var tags)) continue;
                var name = tags.TryGetProperty("name", out var n) ? n.GetString() : null; if (string.IsNullOrWhiteSpace(name)) continue;
                var category = tags.TryGetProperty("tourism", out var t) ? t.GetString() : (tags.TryGetProperty("amenity", out var a) ? a.GetString() : "place");
                double? lat = item.TryGetProperty("lat", out var la) ? la.GetDouble() : (item.TryGetProperty("center", out var ce) && ce.TryGetProperty("lat", out var cla) ? cla.GetDouble() : null);
                double? lon = item.TryGetProperty("lon", out var lo) ? lo.GetDouble() : (item.TryGetProperty("center", out var ce2) && ce2.TryGetProperty("lon", out var clo) ? clo.GetDouble() : null);
                places.Add(new NearbyPlace(name, category ?? "place", lat, lon, "OpenStreetMap"));
            }
            var distinct = places.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).Take(60).ToList();
            _cache.Set(key, distinct, TimeSpan.FromHours(24)); return distinct;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        { _logger.LogWarning(ex, "Overpass API failed for {City}", city.Name); return Array.Empty<NearbyPlace>(); }
    }


    /// <summary>Hotels, guest houses and hostels near a city centre from OpenStreetMap (free, community-mapped).</summary>
    public async Task<IReadOnlyList<StayPlace>> GetStaysAsync(City city, CancellationToken ct = default)
    {
        var key = $"stays:{city.Id}";
        if (_cache.TryGetValue(key, out IReadOnlyList<StayPlace>? cached) && cached != null) return cached;
        var lat = city.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var lon = city.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var query = $"[out:json][timeout:25];(nwr(around:9000,{lat},{lon})[tourism~'^(hotel|guest_house|hostel|motel|resort)$'][name];);out center tags 120;";
        try
        {
            using var content = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("data", query) });
            using var response = await _clients.CreateClient("overpass").PostAsync("https://overpass-api.de/api/interpreter", content, ct);
            response.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            string? Tag(JsonElement tags, string k) => tags.TryGetProperty(k, out var v) ? v.GetString() : null;
            var list = new List<StayPlace>();
            foreach (var item in doc.RootElement.GetProperty("elements").EnumerateArray())
            {
                if (!item.TryGetProperty("tags", out var tags)) continue;
                var name = Tag(tags, "name"); if (string.IsNullOrWhiteSpace(name)) continue;
                double? la = item.TryGetProperty("lat", out var a) ? a.GetDouble() : (item.TryGetProperty("center", out var c1) && c1.TryGetProperty("lat", out var ca) ? ca.GetDouble() : null);
                double? lo = item.TryGetProperty("lon", out var b) ? b.GetDouble() : (item.TryGetProperty("center", out var c2) && c2.TryGetProperty("lon", out var cb) ? cb.GetDouble() : null);
                int? stars = int.TryParse(Tag(tags, "stars"), out var st) && st is >= 1 and <= 5 ? st : null;
                var image = Tag(tags, "image");
                if (image != null && !image.StartsWith("https://")) image = null;
                var addr = string.Join(", ", new[] { Tag(tags, "addr:street"), Tag(tags, "addr:city") }.Where(x => !string.IsNullOrWhiteSpace(x)));
                list.Add(new StayPlace(name!, Tag(tags, "tourism") ?? "hotel", stars, Tag(tags, "phone") ?? Tag(tags, "contact:phone"),
                    Tag(tags, "website") ?? Tag(tags, "contact:website"), addr, la, lo, image));
            }
            // Rated and better-documented places first; the list is what the community has mapped, not a ranking of quality.
            var result = list.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
                .OrderByDescending(x => x.Stars ?? 0).ThenByDescending(x => x.Website != null || x.Phone != null).ThenBy(x => x.Name)
                .Take(24).ToList();
            _cache.Set(key, result, TimeSpan.FromHours(24));
            return result;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        { _logger.LogWarning(ex, "Overpass stays lookup failed for {City}", city.Name); return Array.Empty<StayPlace>(); }
    }

    private static string CodeDescription(int code) => code switch { 0 => "Clear sky", 1 => "Mainly clear", 2 => "Partly cloudy", 3 => "Overcast", 45 or 48 => "Fog", 51 or 53 or 55 => "Drizzle", 61 or 63 or 65 => "Rain", 71 or 73 or 75 => "Snow", 80 or 81 or 82 => "Rain showers", 95 or 96 or 99 => "Thunderstorm", _ => "Variable conditions" };
}

public sealed record WeatherInfo(string City, double TemperatureC, double FeelsLikeC, int HumidityPercent, double PrecipitationMm, double WindKmh, string Condition, List<string> Dates, List<double> MaxTemps, List<double> MinTemps, List<int> RainChance);
public sealed record NearbyPlace(string Name, string Category, double? Latitude, double? Longitude, string Source);
public sealed record StayPlace(string Name, string Type, int? Stars, string? Phone, string? Website, string Address, double? Latitude, double? Longitude, string? ImageUrl);
