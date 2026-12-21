using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace musafir.Services;

/// <summary>
/// Fetches a real photo for a destination from the free Wikipedia REST API (no key needed) and caches it for a week.
/// Photos come from Wikimedia Commons; the page link is returned so the UI can credit the source.
/// </summary>
public sealed class DestinationImageService
{
    private static readonly Dictionary<string, string> WikiTitles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Hunza"] = "Hunza Valley",
        ["Hunza Valley"] = "Hunza Valley",
        ["Swat"] = "Swat Valley",
        ["Swat Valley"] = "Swat Valley",
        ["Naran"] = "Naran",
        ["Murree"] = "Murree",
        ["Gilgit"] = "Gilgit",
        ["Skardu"] = "Skardu",
        ["Khaplu"] = "Khaplu",
        ["Astore"] = "Astore District",
        ["Chitral"] = "Chitral",
        ["Mingora"] = "Mingora",
        ["Taxila"] = "Taxila",
        ["Islamabad"] = "Islamabad",
        ["Lahore"] = "Lahore",
        ["Karachi"] = "Karachi",
        ["Quetta"] = "Quetta",
        ["Gwadar"] = "Gwadar",
        ["Peshawar"] = "Peshawar",
        ["Multan"] = "Multan",
        ["Faisalabad"] = "Faisalabad",
        ["Rawalpindi"] = "Rawalpindi",
        ["Hyderabad"] = "Hyderabad, Sindh",
        ["Abbottabad"] = "Abbottabad",
        ["Bahawalpur"] = "Bahawalpur",
        ["Sialkot"] = "Sialkot",
        ["Sahiwal"] = "Sahiwal",
        ["Rahim Yar Khan"] = "Rahim Yar Khan",
        ["Dera Ghazi Khan"] = "Dera Ghazi Khan"
    };

    private readonly IHttpClientFactory _clients;
    private readonly IMemoryCache _cache;
    private readonly ILogger<DestinationImageService> _log;

    public DestinationImageService(IHttpClientFactory clients, IMemoryCache cache, ILogger<DestinationImageService> log)
    { _clients = clients; _cache = cache; _log = log; }

    public async Task<DestinationImage?> GetAsync(string name, CancellationToken ct = default)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0 || name.Length > 60) return null;
        var key = "destimg:" + name.ToLowerInvariant();
        if (_cache.TryGetValue(key, out ImageCacheEntry? cached)) return cached?.Image;

        var title = WikiTitles.TryGetValue(name, out var t) ? t : name;
        var url = "https://en.wikipedia.org/api/rest_v1/page/summary/" + Uri.EscapeDataString(title.Replace(' ', '_'));
        try
        {
            var client = _clients.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(8);
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            // Wikimedia asks every client to identify itself.
            req.Headers.UserAgent.ParseAdd("MusafirPakistanTripPlanner/1.0 (Pakistan travel planning application)");
            req.Headers.Accept.ParseAdd("application/json");
            using var res = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!res.IsSuccessStatusCode) { _cache.Set(key, new ImageCacheEntry(null), TimeSpan.FromHours(1)); return null; }
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
            var root = doc.RootElement;
            string? src = null;
            if (root.TryGetProperty("thumbnail", out var th) && th.TryGetProperty("source", out var s1)) src = s1.GetString();
            // The REST summary thumbnail is preferred because it is already resized for cards.
            // Fall back to originalimage only when Wikipedia has no thumbnail rendition.
            if (string.IsNullOrWhiteSpace(src) && root.TryGetProperty("originalimage", out var og) && og.TryGetProperty("source", out var s2)) src = s2.GetString();
            if (string.IsNullOrWhiteSpace(src) || !Uri.TryCreate(src, UriKind.Absolute, out var imageUri) || imageUri.Scheme != Uri.UriSchemeHttps || !imageUri.Host.Equals("upload.wikimedia.org", StringComparison.OrdinalIgnoreCase))
            {
                _cache.Set(key, new ImageCacheEntry(null), TimeSpan.FromHours(6));
                return null;
            }

            var page = root.TryGetProperty("content_urls", out var cu) && cu.TryGetProperty("desktop", out var d) && d.TryGetProperty("page", out var p)
                ? p.GetString() : "https://en.wikipedia.org/wiki/" + Uri.EscapeDataString(title.Replace(' ', '_'));
            var image = new DestinationImage(name, src, page ?? "");
            _cache.Set(key, new ImageCacheEntry(image), TimeSpan.FromDays(7));
            return image;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _log.LogWarning(ex, "Wikipedia image lookup failed for {Name}", name);
            _cache.Set(key, new ImageCacheEntry(null), TimeSpan.FromMinutes(30));
            return null;
        }
    }
}

public sealed record DestinationImage(string Name, string Url, string SourcePage);
internal sealed record ImageCacheEntry(DestinationImage? Image);
