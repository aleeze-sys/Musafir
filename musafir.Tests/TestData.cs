using musafir.Services.Transport;

namespace musafir.Tests;

/// <summary>A tiny made-up network so the route tests never depend on the real JSON file.</summary>
internal static class TestData
{
    public static readonly CityPoint Lahore = new("Lahore", 31.5204, 74.3587);
    public static readonly CityPoint Islamabad = new("Islamabad", 33.6844, 73.0479);
    public static readonly CityPoint Skardu = new("Skardu", 35.2971, 75.6333);
    public static readonly CityPoint Karachi = new("Karachi", 24.8607, 67.0011);

    public static Dictionary<string, CityPoint> Cities() =>
        new(StringComparer.OrdinalIgnoreCase)
        {
            [Lahore.Name] = Lahore, [Islamabad.Name] = Islamabad, [Skardu.Name] = Skardu, [Karachi.Name] = Karachi
        };

    public static ServiceRow Row(string from, string to, string mode, string op, double hours, double min, double max, int[]? months = null) =>
        new() { From = from, To = to, Mode = mode, Operator = op, Hours = hours, Fare = new[] { min, max }, Months = months };

    /// <summary>
    /// Lahore - Islamabad : two bus companies (4 h / 4.5 h)
    /// Islamabad - Skardu : a flight (1.25 h, PKR 20,000-30,000) and a summer-only bus (22 h, PKR 4,500-6,500)
    /// Karachi has no service at all.
    /// </summary>
    public static NetworkFile Network()
    {
        var net = new NetworkFile { LastReviewed = "2026-01-01" };
        net.Airports["Islamabad"] = new AirportInfo { Code = "ISB", Name = "Islamabad Airport" };
        net.Airports["Skardu"] = new AirportInfo { Code = "KDU", Name = "Skardu Airport" };
        net.Services.Add(Row("Lahore", "Islamabad", "bus", "Daewoo", 4, 1500, 2500));
        net.Services.Add(Row("Lahore", "Islamabad", "bus", "Faisal Movers", 4.5, 1400, 2200));
        net.Services.Add(Row("Islamabad", "Skardu", "flight", "PIA", 1.25, 20000, 30000));
        net.Services.Add(Row("Islamabad", "Skardu", "bus", "NATCO", 22, 4500, 6500, new[] { 5, 6, 7, 8, 9 }));
        return net;
    }
}
