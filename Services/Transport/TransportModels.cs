namespace musafir.Services.Transport;

// ---------- Data file (Data/Transport/pakistan-network.json) ----------
public sealed class NetworkFile
{
    public string LastReviewed { get; set; } = "";
    public Dictionary<string, ProviderInfo> Providers { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, AirportInfo> Airports { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<ServiceRow> Services { get; set; } = new();
    public CarAssumptions Car { get; set; } = new();
}

public sealed class ProviderInfo { public string Name { get; set; } = ""; public string Url { get; set; } = ""; }

public sealed class AirportInfo
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int TransferMin { get; set; } = 30;
    public double[] TransferFare { get; set; } = { 800, 1800 };
}

public sealed class ServiceRow
{
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public string Mode { get; set; } = "";          // bus | train | flight | local
    public string Operator { get; set; } = "";
    public string Provider { get; set; } = "";
    public double Hours { get; set; }
    public double[] Fare { get; set; } = { 0, 0 };   // [min, max] PKR per person
    public int[]? Months { get; set; }               // optional seasonal restriction (1-12)
    public string? Note { get; set; }
}

public sealed class CarAssumptions
{
    public double PetrolPkrPerLitre { get; set; } = 280;
    public double KmPerLitre { get; set; } = 11;
    public double ExtraPkrPerKm { get; set; } = 9;           // maintenance + tolls
    public double[] HirePkrPerKm { get; set; } = { 35, 60 }; // car with driver
    public int SeatsPerVehicle { get; set; } = 4;
}

// ---------- Results sent to the browser ----------
public sealed class BookingLink { public string Label { get; set; } = ""; public string Url { get; set; } = ""; }

public sealed class RouteStep
{
    public string Kind { get; set; } = "";      // bus | train | flight | taxi | local | car
    public string Title { get; set; } = "";
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public double Hours { get; set; }
    public decimal FareMin { get; set; }
    public decimal FareMax { get; set; }
    public string? Operator { get; set; }
    public string? Note { get; set; }
    public List<BookingLink> Links { get; set; } = new();
}

public sealed class RouteOption
{
    public string Title { get; set; } = "";
    public List<string> Tags { get; set; } = new();       // BEST / CHEAPEST / FASTEST
    public List<string> Modes { get; set; } = new();      // for icons
    public double Hours { get; set; }
    public decimal FareMin { get; set; }                  // per person
    public decimal FareMax { get; set; }
    public List<string> Cities { get; set; } = new();     // for the map
    public List<RouteStep> Steps { get; set; } = new();
    public bool IsDrive { get; set; }
    public double Score { get; set; }
}

public sealed class RouteSection
{
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public List<RouteOption> Options { get; set; } = new();
    public string? Message { get; set; }
}

public sealed record CityPoint(string Name, double Lat, double Lon);
public sealed record RoadInfo(double DistanceKm, double Hours, bool IsLiveRoute);
