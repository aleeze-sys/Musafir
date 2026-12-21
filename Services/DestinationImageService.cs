using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace musafir.Services;

/// <summary>
/// Finds a real photo for a destination, attraction or hotel using free Wikimedia APIs (no key needed) and caches it.
/// Step 1: Wikipedia article search with page thumbnails. Step 2: Wikimedia Commons image-file search.
/// The page link is returned so the UI can credit the source.
/// </summary>
public sealed class DestinationImageService
{
    private const string UserAgent = "MusafirPakistanTripPlanner/1.0 (https://github.com; musafir@example.com)";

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

    // Words that mark flags, locator maps, logos and other non-photo files.
    private static readonly string[] RejectedWords =
    {
        ".svg", "flag", "locator", "location map", "location_map", "map of", "map_of", "_map", " map", "coat of arms",
        "coat_of_arms", "logo", "emblem", "seal of"
    };

    private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

    private static readonly SemaphoreSlim Gate = new(1, 1); // one Wikimedia request at a time
    private readonly IHttpClientFactory _clients;
    private readonly IMemoryCache _cache;
    private readonly ILogger<DestinationImageService> _log;

    public DestinationImageService(IHttpClientFactory clients, IMemoryCache cache, ILogger<DestinationImageService> log)
    { _clients = clients; _cache = cache; _log = log; }

    public async Task<DestinationImage?> GetAsync(string name, CancellationToken ct = default)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0 || name.Length > 120) return null;
        var key = "destimg:v6:" + name.ToLowerInvariant();
        if (_cache.TryGetValue(key, out ImageCacheEntry? cached)) return cached?.Image;

        var title = WikiTitles.TryGetValue(name, out var t) ? t : name;
        var query = Uri.EscapeDataString(title + " Pakistan");
        try
        {
            // Step 1: Wikipedia article thumbnails.
            var wikiUrl = "https://en.wikipedia.org/w/api.php?action=query&format=json&formatversion=2&generator=search"
                + "&prop=pageimages|info&inprop=url&pithumbsize=640&gsrlimit=3&gsrsearch=" + query;
            var wiki = await SendJsonAsync(wikiUrl, ct);
            if (wiki.Failed) return Remember(key, null, TimeSpan.FromMinutes(1));
            var image = PickFromWikipedia(wiki.Doc, name);
            wiki.Doc?.Dispose();
            if (image != null) return Remember(key, image, TimeSpan.FromDays(7));

            // Step 2: Wikimedia Commons image files.
            var commonsUrl = "https://commons.wikimedia.org/w/api.php?action=query&format=json&formatversion=2&generator=search"
                + "&prop=imageinfo|info&iiprop=url&inprop=url&iiurlwidth=640&gsrnamespace=6&gsrlimit=5&gsrsearch=" + query;
            var commons = await SendJsonAsync(commonsUrl, ct);
            if (commons.Failed) return Remember(key, null, TimeSpan.FromMinutes(1));
            image = PickFromCommons(commons.Doc, name);
            commons.Doc?.Dispose();
            return image != null
                ? Remember(key, image, TimeSpan.FromDays(7))
                : Remember(key, null, TimeSpan.FromHours(6));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            if (ct.IsCancellationRequested) throw;
            _log.LogWarning(ex, "Wikimedia image lookup failed for {Name}", name);
            return Remember(key, null, TimeSpan.FromMinutes(30));
        }
    }

    private DestinationImage? Remember(string key, DestinationImage? image, TimeSpan ttl)
    {
        _cache.Set(key, new ImageCacheEntry(image), ttl);
        return image;
    }

    private async Task<(JsonDocument? Doc, bool Failed)> SendJsonAsync(string url, CancellationToken ct)
    {
        var client = _clients.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(8);
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        // Wikimedia asks every client to identify itself; generic agents get 403 Forbidden.
        req.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        req.Headers.Accept.ParseAdd("application/json");
        HttpResponseMessage sent;
        await Gate.WaitAsync(ct);
        try
        {
            sent = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            await Task.Delay(150, ct);
        }
        finally { Gate.Release(); }
        using var res = sent;
        if (!res.IsSuccessStatusCode)
        {
            _log.LogWarning("Wikimedia lookup failed for {Url}: HTTP {Status}", url, (int)res.StatusCode);
            return (null, true);
        }
        return (JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct)), false);
    }

    private static IEnumerable<JsonElement> OrderedPages(JsonDocument? doc)
    {
        if (doc == null) yield break;
        if (!doc.RootElement.TryGetProperty("query", out var q) || !q.TryGetProperty("pages", out var pages) || pages.ValueKind != JsonValueKind.Array) yield break;
        var list = pages.EnumerateArray().ToList();
        // generator=search returns an "index" per page giving relevance order.
        foreach (var page in list.OrderBy(p => p.TryGetProperty("index", out var i) && i.TryGetInt32(out var n) ? n : int.MaxValue))
            yield return page;
    }

    private static DestinationImage? PickFromWikipedia(JsonDocument? doc, string name)
    {
        foreach (var page in OrderedPages(doc))
        {
            if (!page.TryGetProperty("thumbnail", out var th) || !th.TryGetProperty("source", out var s)) continue;
            var src = s.GetString();
            var pageTitle = page.TryGetProperty("title", out var tt) ? tt.GetString() ?? "" : "";
            if (!IsAcceptable(src, pageTitle)) continue;
            var link = page.TryGetProperty("fullurl", out var fu) ? fu.GetString() : null;
            link ??= "https://en.wikipedia.org/wiki/" + Uri.EscapeDataString(pageTitle.Replace(' ', '_'));
            return new DestinationImage(name, src!, link);
        }
        return null;
    }

    private static DestinationImage? PickFromCommons(JsonDocument? doc, string name)
    {
        foreach (var page in OrderedPages(doc))
        {
            var fileTitle = page.TryGetProperty("title", out var tt) ? tt.GetString() ?? "" : "";
            if (!page.TryGetProperty("imageinfo", out var infos) || infos.ValueKind != JsonValueKind.Array || infos.GetArrayLength() == 0) continue;
            var info = infos[0];
            var src = info.TryGetProperty("thumburl", out var tu) ? tu.GetString() : null;
            if (string.IsNullOrWhiteSpace(src) && info.TryGetProperty("url", out var u)) src = u.GetString();
            // Filter on the original file name as well as the rendered thumbnail URL.
            var original = info.TryGetProperty("url", out var ou) ? ou.GetString() : src;
            if (!IsAcceptable(src, fileTitle) || !IsAcceptable(original, fileTitle)) continue;
            var link = page.TryGetProperty("fullurl", out var fu) ? fu.GetString() : null;
            link ??= "https://commons.wikimedia.org/wiki/" + Uri.EscapeDataString(fileTitle.Replace(' ', '_'));
            return new DestinationImage(name, src!, link);
        }
        return null;
    }

    private static bool IsAcceptable(string? src, string title)
    {
        if (string.IsNullOrWhiteSpace(src) || !Uri.TryCreate(src, UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttps) return false;
        // Any Wikimedia host is fine (upload.wikimedia.org, commons.wikimedia.org, ...).
        if (!uri.Host.EndsWith("wikimedia.org", StringComparison.OrdinalIgnoreCase)) return false;
        var path = Uri.UnescapeDataString(uri.AbsolutePath).ToLowerInvariant();
        var haystack = path + " " + (title ?? "").ToLowerInvariant();
        foreach (var bad in RejectedWords)
            if (haystack.Contains(bad, StringComparison.Ordinal)) return false;
        // Thumbnails of other formats end in .jpg/.png (e.g. .tif.jpg); require a plain photo type at the end.
        return AllowedExtensions.Any(ext => path.EndsWith(ext, StringComparison.Ordinal));
    }
}

public sealed record DestinationImage(string Name, string Url, string SourcePage);
internal sealed record ImageCacheEntry(DestinationImage? Image);
