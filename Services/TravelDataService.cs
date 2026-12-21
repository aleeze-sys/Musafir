using System.Net.Http.Json;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using musafir.Models;
using musafir.Repositories.Interfaces;

namespace musafir.Services;

public sealed class TravelDataService
{
    private static readonly string[] OverpassEndpoints =
    {
        "https://overpass-api.de/api/interpreter",
        "https://overpass.kumi.systems/api/interpreter",
        "https://overpass.nchc.org.tw/api/interpreter"
    };

    private readonly IHttpClientFactory _clients;
    private readonly IMemoryCache _cache;
    private readonly ILogger<TravelDataService> _logger;
    private readonly IPlaceRepository _places;
    private readonly DestinationImageService _images;

    public TravelDataService(IHttpClientFactory clients, IMemoryCache cache, ILogger<TravelDataService> logger,
        IPlaceRepository places, DestinationImageService images)
    {
        _clients = clients;
        _cache = cache;
        _logger = logger;
        _places = places;
        _images = images;
    }

    public async Task<WeatherInfo?> GetWeatherAsync(City city, CancellationToken ct = default)
    {
        var key = $"weather:{city.Id}:{DateTime.UtcNow:yyyyMMddHH}";
        if (_cache.TryGetValue(key, out WeatherInfo? cached)) return cached;
        var lat = city.Latitude.ToString(CultureInfo.InvariantCulture);
        var lon = city.Longitude.ToString(CultureInfo.InvariantCulture);
        var url = $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}&current=temperature_2m,relative_humidity_2m,apparent_temperature,precipitation,weather_code,wind_speed_10m&hourly=temperature_2m,precipitation_probability,relative_humidity_2m,wind_speed_10m,weather_code&daily=temperature_2m_max,temperature_2m_min,precipitation_probability_max&timezone=Asia%2FKarachi&forecast_days=7";
        try
        {
            var data = await _clients.CreateClient().GetFromJsonAsync<JsonElement>(url, ct);
            var current = data.GetProperty("current");
            var daily = data.GetProperty("daily");
            var hourly = data.GetProperty("hourly");
            var times = hourly.GetProperty("time").EnumerateArray().Select(x => x.GetString()!).ToList();
            var temps = hourly.GetProperty("temperature_2m").EnumerateArray().Select(x => x.GetDouble()).ToList();
            var rain = hourly.GetProperty("precipitation_probability").EnumerateArray().Select(x => x.GetInt32()).ToList();
            var humidity = hourly.GetProperty("relative_humidity_2m").EnumerateArray().Select(x => x.GetInt32()).ToList();
            var wind = hourly.GetProperty("wind_speed_10m").EnumerateArray().Select(x => x.GetDouble()).ToList();
            var codes = hourly.GetProperty("weather_code").EnumerateArray().Select(x => x.GetInt32()).ToList();
            var hours = times.Select((time, i) => new WeatherHour(time, temps[i], rain[i], humidity[i], wind[i], CodeDescription(codes[i]))).ToList();
            var result = new WeatherInfo(city.Name, current.GetProperty("temperature_2m").GetDouble(),
                current.GetProperty("apparent_temperature").GetDouble(), current.GetProperty("relative_humidity_2m").GetInt32(),
                current.GetProperty("precipitation").GetDouble(), current.GetProperty("wind_speed_10m").GetDouble(),
                CodeDescription(current.GetProperty("weather_code").GetInt32()),
                daily.GetProperty("time").EnumerateArray().Select(x => x.GetString()!).ToList(),
                daily.GetProperty("temperature_2m_max").EnumerateArray().Select(x => x.GetDouble()).ToList(),
                daily.GetProperty("temperature_2m_min").EnumerateArray().Select(x => x.GetDouble()).ToList(),
                daily.GetProperty("precipitation_probability_max").EnumerateArray().Select(x => x.GetInt32()).ToList(), hours);
            _cache.Set(key, result, TimeSpan.FromMinutes(45));
            return result;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or KeyNotFoundException or InvalidOperationException or JsonException)
        {
            _logger.LogWarning(ex, "Weather API failed for {City}", city.Name);
            return null;
        }
    }

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<NearbyPlace>> CuratedPakistaniAttractions =
        new Dictionary<string, IReadOnlyList<NearbyPlace>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Skardu"] = new[]
            {
                new NearbyPlace("Shangrila Lake", "lake", 35.2978, 75.6253, "Musafir curated directory", "attraction", "Lower Kachura Lake, Skardu", null),
                new NearbyPlace("Shigar Fort", "historic", 35.4237, 75.7350, "Musafir curated directory", "attraction", "Shigar Valley", null),
                new NearbyPlace("Satpara Lake", "lake", 35.0000, 75.0000, "Musafir curated directory", "attraction", "Skardu District", null)
            },
            ["Hunza"] = new[]
            {
                new NearbyPlace("Baltit Fort", "historic", 36.3167, 74.6500, "Musafir curated directory", "attraction", "Karimabad, Hunza", null),
                new NearbyPlace("Altit Fort", "historic", 36.3090, 74.6690, "Musafir curated directory", "attraction", "Altit, Hunza", null),
                new NearbyPlace("Attabad Lake", "lake", 36.3667, 74.8667, "Musafir curated directory", "attraction", "Gojal, Hunza", null)
            },
            ["Gilgit"] = new[]
            {
                new NearbyPlace("Kargah Buddha", "historic", 35.9180, 74.2910, "Musafir curated directory", "attraction", "Kargah Valley, Gilgit", null),
                new NearbyPlace("Gilgit River Viewpoint", "viewpoint", 35.9200, 74.3100, "Musafir curated directory", "attraction", "Gilgit", null)
            },
            ["Swat"] = new[]
            {
                new NearbyPlace("Swat Museum", "museum", 34.7500, 72.3570, "Musafir curated directory", "attraction", "Saidu Sharif", null),
                new NearbyPlace("Fizagat Park", "park", 34.7850, 72.3650, "Musafir curated directory", "attraction", "Mingora, Swat", null)
            },
            ["Naran"] = new[]
            {
                new NearbyPlace("Lake Saif ul Malook", "lake", 34.8810, 73.6960, "Musafir curated directory", "attraction", "Naran Kaghan", null),
                new NearbyPlace("Lalazar Plateau", "viewpoint", 34.9350, 73.6500, "Musafir curated directory", "attraction", "Naran Kaghan", null)
            },
            ["Murree"] = new[]
            {
                new NearbyPlace("Mall Road Murree", "attraction", 33.9070, 73.3940, "Musafir curated directory", "attraction", "Murree", null),
                new NearbyPlace("Kashmir Point", "viewpoint", 33.9110, 73.3970, "Musafir curated directory", "attraction", "Murree", null)
            },
            ["Islamabad"] = new[]
            {
                new NearbyPlace("Faisal Mosque", "place_of_worship", 33.7295, 73.0372, "Musafir curated directory", "attraction", "Shah Faisal Avenue, Islamabad", null),
                new NearbyPlace("Pakistan Monument", "attraction", 33.6938, 73.0652, "Musafir curated directory", "attraction", "Shakarparian, Islamabad", null),
                new NearbyPlace("Lok Virsa Museum", "museum", 33.6870, 73.0760, "Musafir curated directory", "attraction", "Shakarparian, Islamabad", null)
            },
            ["Lahore"] = new[]
            {
                new NearbyPlace("Lahore Fort", "historic", 31.5880, 74.3150, "Musafir curated directory", "attraction", "Walled City, Lahore", null),
                new NearbyPlace("Badshahi Mosque", "place_of_worship", 31.5880, 74.3100, "Musafir curated directory", "attraction", "Walled City, Lahore", null),
                new NearbyPlace("Shalimar Gardens", "historic", 31.5890, 74.3830, "Musafir curated directory", "attraction", "Lahore", null)
            },
            ["Karachi"] = new[]
            {
                new NearbyPlace("Mazar-e-Quaid", "historic", 24.8740, 67.0390, "Musafir curated directory", "attraction", "Jamshed Town, Karachi", null),
                new NearbyPlace("Mohatta Palace", "museum", 24.8138, 67.0300, "Musafir curated directory", "attraction", "Clifton, Karachi", null),
                new NearbyPlace("Pakistan Maritime Museum", "museum", 24.8850, 67.0940, "Musafir curated directory", "attraction", "Karsaz, Karachi", null)
            },
            ["Quetta"] = new[]
            {
                new NearbyPlace("Hanna Lake", "lake", 30.2520, 67.0870, "Musafir curated directory", "attraction", "Hanna Urak, Quetta", null),
                new NearbyPlace("Quaid-e-Azam Residency", "historic", 30.2580, 67.5880, "Musafir curated directory", "attraction", "Ziarat, Balochistan", null)
            }
        };

    public async Task<IReadOnlyList<NearbyPlace>> GetNearbyAsync(City city, CancellationToken ct = default)
    {
        var key = $"nearby:v3:{city.Id}";
        if (_cache.TryGetValue(key, out IReadOnlyList<NearbyPlace>? cached) && cached != null) return cached;
        var lat = city.Latitude.ToString(CultureInfo.InvariantCulture);
        var lon = city.Longitude.ToString(CultureInfo.InvariantCulture);
        var query = $"[out:json][timeout:30];(nwr(around:15000,{lat},{lon})[name][tourism~'^(attraction|museum|gallery|viewpoint|theme_park|zoo|aquarium)$'];nwr(around:15000,{lat},{lon})[name][historic];nwr(around:15000,{lat},{lon})[name][leisure~'^(park|garden|nature_reserve)$'];nwr(around:15000,{lat},{lon})[name][amenity~'^(place_of_worship|restaurant|cafe|marketplace)$'];);out center tags;";
        IReadOnlyList<NearbyPlace> result;
        try
        {
            using var doc = await QueryOverpassAsync(query, ct);
            var items = new List<NearbyPlace>();
            foreach (var element in doc.RootElement.GetProperty("elements").EnumerateArray())
            {
                if (!element.TryGetProperty("tags", out var tags)) continue;
                var name = GetTag(tags, "name");
                if (string.IsNullOrWhiteSpace(name)) continue;
                var category = GetTag(tags, "tourism") ?? GetTag(tags, "historic") ?? GetTag(tags, "leisure") ?? GetTag(tags, "amenity") ?? "place";
                var (placeLat, placeLon) = Coordinates(element);
                if (placeLat == null || placeLon == null) continue;
                var kind = IsServiceCategory(category) ? "service" : "attraction";
                var address = string.Join(", ", new[] { GetTag(tags, "addr:street"), GetTag(tags, "addr:suburb") }.Where(x => !string.IsNullOrWhiteSpace(x)));
                items.Add(new NearbyPlace(name.Trim(), category, placeLat, placeLon, "OpenStreetMap", kind, address, null));
            }
            result = items.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).Take(80).ToList();
            if (result.Count == 0) result = await GetStoredPlacesAsync(city, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            _logger.LogWarning(ex, "Overpass attractions lookup failed for {City}; using SQL Places fallback", city.Name);
            result = await GetStoredPlacesAsync(city, ct);
        }
        if (CuratedPakistaniAttractions.TryGetValue(city.Name, out var curated))
        {
            var known = result.Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            result = result.Concat(curated.Where(x => !known.Contains(x.Name))).ToList();
        }
        var enriched = await AddImagesAsync(city, result, ct);
        _cache.Set(key, enriched, TimeSpan.FromHours(18));
        return enriched;
    }

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<StayPlace>> CuratedPakistaniStays =
        new Dictionary<string, IReadOnlyList<StayPlace>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Skardu"] = new[]
            {
                new StayPlace("Shangrila Resort Skardu", "resort", null, null, "https://www.shangrilaresorts.com.pk/", "Lower Kachura Lake, Skardu", 35.2978, 75.6253, null),
                new StayPlace("Serena Shigar Fort", "hotel", null, null, "https://www.serenahotels.com/", "Shigar Valley, Skardu", 35.4237, 75.7350, null),
                new StayPlace("Hotel One Skardu", "hotel", null, null, "https://www.hotelone.com.pk/", "Skardu", 35.2958, 75.6380, null)
            },
            ["Hunza"] = new[]
            {
                new StayPlace("Hunza Serena Inn", "hotel", null, null, "https://www.serenahotels.com/", "Karimabad, Hunza", 36.3167, 74.6500, null),
                new StayPlace("Eagle's Nest Hotel", "hotel", null, null, null, "Duikar, Hunza", 36.3664, 74.8560, null),
                new StayPlace("Roomy Daastaan Hotel", "hotel", null, null, "https://roomy.pk/", "Karimabad, Hunza", 36.3177, 74.6518, null)
            },
            ["Gilgit"] = new[]
            {
                new StayPlace("Gilgit Serena Hotel", "hotel", null, null, "https://www.serenahotels.com/", "Jutial, Gilgit", 35.9208, 74.3080, null),
                new StayPlace("Riverdale Resort", "resort", null, null, null, "Gilgit", 35.9172, 74.3290, null)
            },
            ["Swat"] = new[]
            {
                new StayPlace("Swat Serena Hotel", "hotel", null, null, "https://www.serenahotels.com/", "Saidu Sharif, Swat", 34.7795, 72.3600, null),
                new StayPlace("Malam Jabba Resort", "resort", null, null, "https://malamjabba.com/", "Malam Jabba, Swat", 34.7980, 72.5730, null)
            },
            ["Naran"] = new[]
            {
                new StayPlace("PTDC Motel Naran", "hotel", null, null, "https://ptdc.gov.pk/", "Naran, Kaghan Valley", 34.9080, 73.6500, null),
                new StayPlace("Pine Park Hotel Naran", "hotel", null, null, null, "Naran, Kaghan Valley", 34.9090, 73.6515, null)
            },
            ["Murree"] = new[]
            {
                new StayPlace("Pearl Continental Hotel Bhurban", "hotel", null, null, "https://www.pchotels.com/", "Bhurban, Murree", 33.9565, 73.4520, null),
                new StayPlace("Lockwood Hotel Murree", "hotel", null, null, null, "Mall Road, Murree", 33.9070, 73.3940, null)
            },
            ["Islamabad"] = new[]
            {
                new StayPlace("Islamabad Serena Hotel", "hotel", null, null, "https://www.serenahotels.com/", "Khayaban-e-Suharwardy, Islamabad", 33.7294, 73.0931, null),
                new StayPlace("Islamabad Marriott Hotel", "hotel", null, null, "https://www.marriott.com/", "Agha Khan Road, Islamabad", 33.7307, 73.0878, null),
                new StayPlace("Mövenpick Hotel Centaurus Islamabad", "hotel", null, null, "https://movenpick.accor.com/", "The Centaurus, Islamabad", 33.7077, 73.0501, null)
            },
            ["Lahore"] = new[]
            {
                new StayPlace("Pearl Continental Hotel Lahore", "hotel", null, null, "https://www.pchotels.com/", "Mall Road, Lahore", 31.5204, 74.3587, null),
                new StayPlace("Avari Lahore", "hotel", null, null, "https://www.avari.com/", "Mall Road, Lahore", 31.5497, 74.3270, null),
                new StayPlace("Faletti's Hotel Lahore", "hotel", null, null, "https://falettis.com/", "Egerton Road, Lahore", 31.5602, 74.3278, null)
            },
            ["Karachi"] = new[]
            {
                new StayPlace("Pearl Continental Hotel Karachi", "hotel", null, null, "https://www.pchotels.com/", "Club Road, Karachi", 24.8476, 67.0306, null),
                new StayPlace("Karachi Marriott Hotel", "hotel", null, null, "https://www.marriott.com/", "Abdullah Haroon Road, Karachi", 24.8490, 67.0300, null),
                new StayPlace("Mövenpick Hotel Karachi", "hotel", null, null, "https://movenpick.accor.com/", "Club Road, Karachi", 24.8465, 67.0318, null)
            },
            ["Quetta"] = new[]
            {
                new StayPlace("Quetta Serena Hotel", "hotel", null, null, "https://www.serenahotels.com/", "Shahrah-e-Zarghoon, Quetta", 30.1798, 66.9750, null)
            }
        };

    public async Task<IReadOnlyList<StayPlace>> GetStaysAsync(City city, CancellationToken ct = default)
    {
        var key = $"stays:v4:{city.Id}";
        if (_cache.TryGetValue(key, out IReadOnlyList<StayPlace>? cached) && cached != null) return cached;

        var lat = city.Latitude.ToString(CultureInfo.InvariantCulture);
        var lon = city.Longitude.ToString(CultureInfo.InvariantCulture);
        // nwr expands to node, way and relation. The 15km radius includes outlying resorts and campsites.
        var query = $"[out:json][timeout:30];(nwr(around:15000,{lat},{lon})[name][tourism~'^(hotel|guest_house|hostel|motel|resort|chalet|camp_site)$'];);out center tags;";
        var list = new List<StayPlace>();
        try
        {
            using var doc = await QueryOverpassAsync(query, ct);
            foreach (var element in doc.RootElement.GetProperty("elements").EnumerateArray())
            {
                if (!element.TryGetProperty("tags", out var tags)) continue;
                var name = GetTag(tags, "name");
                if (string.IsNullOrWhiteSpace(name)) continue;
                var (placeLat, placeLon) = Coordinates(element);
                if (placeLat == null || placeLon == null) continue;
                var type = GetTag(tags, "tourism") ?? "hotel";
                int? stars = int.TryParse(GetTag(tags, "stars"), out var starValue) && starValue is >= 1 and <= 5 ? starValue : null;
                var address = string.Join(", ", new[] { GetTag(tags, "addr:street"), GetTag(tags, "addr:suburb"), GetTag(tags, "addr:city") }.Where(x => !string.IsNullOrWhiteSpace(x)));
                var image = GetTag(tags, "image");
                if (string.IsNullOrWhiteSpace(image) || !Uri.TryCreate(image, UriKind.Absolute, out var imageUri) || imageUri.Scheme != Uri.UriSchemeHttps) image = null;
                list.Add(new StayPlace(name.Trim(), type, stars, GetTag(tags, "phone") ?? GetTag(tags, "contact:phone"),
                    GetTag(tags, "website") ?? GetTag(tags, "contact:website"), address, placeLat, placeLon, image));
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            _logger.LogWarning(ex, "Overpass stays lookup failed for {City}; using curated and SQL Places fallback", city.Name);
        }

        if (list.Count == 0 && CuratedPakistaniStays.TryGetValue(city.Name, out var curated))
            list.AddRange(curated);

        if (list.Count == 0)
        {
            var stored = await _places.GetByCityAsync(city.Id);
            list.AddRange(stored.Where(p => IsStayCategory(p.Category) || IsStayCategory(p.Kind))
                .Select(p => new StayPlace(p.Name, NormalizeStayType(p.Category, p.Kind), null, null, null,
                    string.IsNullOrWhiteSpace(p.Description) ? city.Name : p.Description, city.Latitude, city.Longitude, null)));
        }

        // If Overpass returns a partial set, supplement it with curated entries not already present.
        if (CuratedPakistaniStays.TryGetValue(city.Name, out var supplements))
        {
            var known = list.Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            list.AddRange(supplements.Where(x => !known.Contains(x.Name)));
        }

        var unique = list.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
            .OrderByDescending(x => x.Stars ?? 0).ThenBy(x => x.Name).Take(60).ToList();
        // one city photo, used when a stay has none of its own
        var cityPhoto = (await _images.GetAsync(city.Name, ct))?.Url;
        var enriched = await Task.WhenAll(unique.Select(async stay =>
        {
            var image = stay.ImageUrl;
            if (string.IsNullOrWhiteSpace(image)) image = cityPhoto;
            return stay with { ImageUrl = image ?? "/images/place-fallback.svg" };
        }));
        _cache.Set(key, enriched, TimeSpan.FromHours(18));
        return enriched;
    }

    private async Task<IReadOnlyList<NearbyPlace>> GetStoredPlacesAsync(City city, CancellationToken ct)
    {
        var stored = await _places.GetByCityAsync(city.Id);
        var results = stored.Select(p => new NearbyPlace(p.Name, string.IsNullOrWhiteSpace(p.Category) ? p.Kind : p.Category,
            null, null, "Musafir city directory", (p.Kind ?? "attraction").ToLowerInvariant(), p.Description, null)).ToList();
        return results;
    }

    private async Task<IReadOnlyList<NearbyPlace>> AddImagesAsync(City city, IReadOnlyList<NearbyPlace> places, CancellationToken ct)
    {
        var cityPhoto = (await _images.GetAsync(city.Name, ct))?.Url;
        var tasks = places.Select(async place =>
        {
            var image = (await _images.GetAsync(place.Name, ct))?.Url ?? cityPhoto ?? "/images/place-fallback.svg";
            return place with { ImageUrl = image };
        });
        return await Task.WhenAll(tasks);
    }

    private async Task<JsonDocument> QueryOverpassAsync(string query, CancellationToken ct)
    {
        Exception? lastError = null;
        foreach (var endpoint in OverpassEndpoints)
        {
            try
            {
                using var content = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("data", query) });
                using var response = await _clients.CreateClient("overpass").PostAsync(endpoint, content, ct);
                if (!response.IsSuccessStatusCode)
                {
                    lastError = new HttpRequestException($"Overpass returned {(int)response.StatusCode} from {endpoint}");
                    continue;
                }
                var stream = await response.Content.ReadAsStreamAsync(ct);
                return await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                lastError = ex;
            }
        }
        throw new HttpRequestException("All public Overpass endpoints failed.", lastError);
    }

    private static string? GetTag(JsonElement tags, string name) => tags.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static (double? Latitude, double? Longitude) Coordinates(JsonElement element)
    {
        if (element.TryGetProperty("lat", out var lat) && element.TryGetProperty("lon", out var lon)) return (lat.GetDouble(), lon.GetDouble());
        if (element.TryGetProperty("center", out var center) && center.TryGetProperty("lat", out var cLat) && center.TryGetProperty("lon", out var cLon)) return (cLat.GetDouble(), cLon.GetDouble());
        return (null, null);
    }

    private static bool IsServiceCategory(string category) => category.ToLowerInvariant() is "restaurant" or "cafe" or "hospital" or "bus_station" or "marketplace";
    private static bool IsStayCategory(string? value) => (value ?? "").ToLowerInvariant() is "hotel" or "guest_house" or "hostel" or "motel" or "resort" or "chalet" or "camp_site";
    private static string NormalizeStayType(string? category, string? kind) => IsStayCategory(category) ? category!.ToLowerInvariant() : IsStayCategory(kind) ? kind!.ToLowerInvariant() : "hotel";

    private static string CodeDescription(int code) => code switch
    {
        0 => "Clear sky", 1 => "Mainly clear", 2 => "Partly cloudy", 3 => "Overcast", 45 or 48 => "Fog",
        51 or 53 or 55 => "Drizzle", 61 or 63 or 65 => "Rain", 71 or 73 or 75 => "Snow",
        80 or 81 or 82 => "Rain showers", 95 or 96 or 99 => "Thunderstorm", _ => "Variable conditions"
    };
}

public sealed record WeatherInfo(string City, double TemperatureC, double FeelsLikeC, int HumidityPercent, double PrecipitationMm, double WindKmh, string Condition, IReadOnlyList<string> Dates, IReadOnlyList<double> MaxTemps, IReadOnlyList<double> MinTemps, IReadOnlyList<int> RainChance, IReadOnlyList<WeatherHour> Hours);
public sealed record WeatherHour(string Time, double TemperatureC, int RainChance, int HumidityPercent, double WindKmh, string Condition);
public sealed record NearbyPlace(string Name, string Category, double? Latitude, double? Longitude, string Source, string Kind, string Description, string? ImageUrl);
public sealed record StayPlace(string Name, string Type, int? Stars, string? Phone, string? Website, string Address, double? Latitude, double? Longitude, string? ImageUrl)
{
    public string Category => Type;
}
