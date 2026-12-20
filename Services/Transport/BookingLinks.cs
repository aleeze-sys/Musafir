using System.Globalization;

namespace musafir.Services.Transport;

/// <summary>Builds "where to book" links. Musafir never books: it sends people to the real seller.</summary>
public static class BookingLinks
{
    public static List<BookingLink> ForGroup(NetworkFile net, IEnumerable<ServiceRow> rows, string from, string to, DateTime? date)
    {
        var list = new List<BookingLink>();
        var rowList = rows.ToList();
        var mode = rowList[0].Mode;

        if (mode == "flight" && net.Airports.TryGetValue(from, out var a) && net.Airports.TryGetValue(to, out var b))
        {
            var q = date.HasValue
                ? $"Flights from {a.Code} to {b.Code} on {date.Value:yyyy-MM-dd}"
                : $"Flights from {a.Code} to {b.Code}";
            list.Add(new BookingLink { Label = "Compare on Google Flights", Url = "https://www.google.com/travel/flights?q=" + Uri.EscapeDataString(q) });
            var sky = $"https://www.skyscanner.net/transport/flights/{a.Code.ToLowerInvariant()}/{b.Code.ToLowerInvariant()}/"
                      + (date.HasValue ? date.Value.ToString("yyMMdd", CultureInfo.InvariantCulture) + "/" : "");
            list.Add(new BookingLink { Label = "Skyscanner", Url = sky });
        }

        foreach (var key in rowList.Select(r => r.Provider).Where(k => !string.IsNullOrWhiteSpace(k)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (net.Providers.TryGetValue(key, out var p) && list.All(l => l.Url != p.Url))
                list.Add(new BookingLink { Label = mode == "local" ? "Open " + p.Name : "Book on " + p.Name, Url = p.Url });
        }

        // Bookme sells bus and flight tickets for many operators, so offer it as a second place to look.
        if ((mode == "bus" || mode == "flight") && net.Providers.TryGetValue("bookme", out var bm) && list.All(l => l.Url != bm.Url))
            list.Add(new BookingLink { Label = "Search on " + bm.Name, Url = bm.Url });

        return list;
    }

    public static string HotelSearch(string city, DateTime? checkIn, int nights = 1)
    {
        var u = "https://www.booking.com/searchresults.html?ss=" + Uri.EscapeDataString(city + ", Pakistan");
        if (checkIn.HasValue)
            u += $"&checkin={checkIn.Value:yyyy-MM-dd}&checkout={checkIn.Value.AddDays(nights):yyyy-MM-dd}";
        return u;
    }

    public static string GoogleHotels(string city) => "https://www.google.com/travel/search?q=" + Uri.EscapeDataString("hotels in " + city + " Pakistan");
}
