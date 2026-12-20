using Microsoft.AspNetCore.Routing;

namespace musafir.Services.Transport;

/// <summary>
/// Finds the realistic ways to get between two Pakistani cities using only services that exist in the
/// curated network, optionally combining modes (e.g. bus to Islamabad, then fly to Skardu).
/// Pure logic: no database or HTTP, so it is easy to test.
/// </summary>
public sealed class RouteFinder
{
    private const int MaxHops = 3;
    private const int MaxOptions = 6;
    private const double ConnectionBufferHours = 1.0;   // waiting between two services
    private const double AirportTimeHours = 2.0;        // check-in, security, boarding, baggage
    // Ranking ("BEST") = expected fare + the cost of the traveller's time. The first 8 hours are valued at
    // 800 PKR/h; every hour beyond that at 2,500 PKR/h, because a 24 h coach ride is far worse than two 12 h ones.
    // Tune these two numbers to make "Best" lean cheaper or faster.
    private const double ValueOfHourPkr = 800;
    private const double ValueOfLongHourPkr = 2500;
    private const double LongJourneyAfterHours = 8;
    // A route is hidden when another one is at least as fast and costs no more than 15% extra.
    private const decimal DominanceTolerance = 1.15m;

    private readonly NetworkFile _net;
    private readonly Dictionary<string, List<EdgeGroup>> _adj = new(StringComparer.OrdinalIgnoreCase);

    public RouteFinder(NetworkFile network)
    {
        _net = network;
        // Services work in both directions. Group by (pair, mode) so alternatives such as Daewoo and Faisal Movers
        // on the same road appear as ONE bus option with both operators listed.
        foreach (var g in _net.Services.GroupBy(s => (Key(s.From, s.To), s.Mode)))
        {
            var first = g.First();
            AddEdge(first.From, first.To, g.ToList());
            AddEdge(first.To, first.From, g.ToList());
        }
    }

    private static (string, string) Key(string a, string b) =>
        string.Compare(a, b, StringComparison.OrdinalIgnoreCase) <= 0 ? (a.ToLowerInvariant(), b.ToLowerInvariant()) : (b.ToLowerInvariant(), a.ToLowerInvariant());

    private void AddEdge(string from, string to, List<ServiceRow> rows)
    {
        if (!_adj.TryGetValue(from, out var list)) _adj[from] = list = new();
        list.Add(new EdgeGroup(from, to, rows));
    }

    private sealed record EdgeGroup(string From, string To, List<ServiceRow> Rows)
    {
        public string Mode => Rows[0].Mode;
    }

    public bool KnowsCity(string city) => _adj.ContainsKey(city);

    public RouteSection Find(CityPoint origin, CityPoint destination, IReadOnlyDictionary<string, CityPoint> cities,
                             int travellers, DateTime? date, RoadInfo? drive)
    {
        var section = new RouteSection { From = origin.Name, To = destination.Name };
        travellers = Math.Max(1, travellers);
        var directKm = Haversine(origin, destination);
        var paths = new List<List<EdgeGroup>>();
        Walk(origin.Name, destination.Name, new List<EdgeGroup>(), new HashSet<string>(StringComparer.OrdinalIgnoreCase) { origin.Name },
             paths, cities, directKm, date);

        var options = new List<RouteOption>();
        foreach (var path in paths) options.Add(BuildOption(path, date));
        if (drive != null && drive.IsLiveRoute) options.Add(BuildDrive(origin, destination, drive, travellers));

        options = RemoveDuplicates(RemoveDominated(options));
        if (options.Count == 0)
        {
            section.Message = $"We could not find a bus, train or flight service between {origin.Name} and {destination.Name} in our Pakistan network. "
                            + "We only show routes that exist. Try a nearby larger city, or add a stop.";
            return section;
        }

        foreach (var o in options) o.Score = Score(o);
        options = options.OrderBy(o => o.Score).ToList();
        var best = options[0];
        var cheapest = options.OrderBy(o => (o.FareMin + o.FareMax) / 2).First();
        var fastest = options.OrderBy(o => o.Hours).First();
        best.Tags.Add("BEST");
        cheapest.Tags.Add("CHEAPEST");
        if (!ReferenceEquals(fastest, cheapest) || !ReferenceEquals(fastest, best)) fastest.Tags.Add("FASTEST");

        // Keep the best few, but never cut the cheapest or the fastest.
        var shown = options.Take(MaxOptions).ToList();
        foreach (var must in new[] { cheapest, fastest })
            if (!shown.Contains(must)) { shown[^1] = must; }
        options = shown.OrderBy(o => o.Score).ToList();
        section.Options = options;
        return section;
    }

    private static double Score(RouteOption o)
    {
        var fare = (double)o.FareMin * 0.65 + (double)o.FareMax * 0.35;   // fares skew to the low end for people who book ahead
        var time = Math.Min(o.Hours, LongJourneyAfterHours) * ValueOfHourPkr + Math.Max(0, o.Hours - LongJourneyAfterHours) * ValueOfLongHourPkr;
        return fare + time;
    }

    // Depth-first search over cities connected by real services, with a detour limit so nothing silly like
    // Lahore -> Karachi -> Islamabad -> Skardu is ever suggested.
    private void Walk(string current, string target, List<EdgeGroup> path, HashSet<string> visited, List<List<EdgeGroup>> result,
                      IReadOnlyDictionary<string, CityPoint> cities, double directKm, DateTime? date)
    {
        if (path.Count >= MaxHops || !_adj.TryGetValue(current, out var edges)) return;
        foreach (var e in edges)
        {
            if (visited.Contains(e.To)) continue;
            var usable = e.Rows.Where(r => r.Months == null || date == null || r.Months.Contains(date.Value.Month)).ToList();
            if (usable.Count == 0) continue;
            var edge = usable.Count == e.Rows.Count ? e : new EdgeGroup(e.From, e.To, usable);

            var next = new List<EdgeGroup>(path) { edge };
            if (DetourTooLarge(next, cities, directKm)) continue;
            // Every hop must move us closer to the destination (twin cities may sidestep by 40 km).
            if (cities.TryGetValue(e.From, out var here) && cities.TryGetValue(e.To, out var there) && cities.TryGetValue(target, out var goal)
                && Haversine(there, goal) > Haversine(here, goal) + 40) continue;

            if (e.To.Equals(target, StringComparison.OrdinalIgnoreCase)) { result.Add(next); continue; }
            visited.Add(e.To);
            Walk(e.To, target, next, visited, result, cities, directKm, date);
            visited.Remove(e.To);
        }
    }

    private static bool DetourTooLarge(List<EdgeGroup> path, IReadOnlyDictionary<string, CityPoint> cities, double directKm)
    {
        double km = 0;
        foreach (var e in path)
        {
            if (!cities.TryGetValue(e.From, out var a) || !cities.TryGetValue(e.To, out var b)) return false;
            km += Haversine(a, b);
        }
        return km > directKm * 1.3 + 80;
    }

    private RouteOption BuildOption(List<EdgeGroup> path, DateTime? date)
    {
        var opt = new RouteOption();
        var titleParts = new List<string>();
        for (var i = 0; i < path.Count; i++)
        {
            var e = path[i];
            var rows = e.Rows;
            var hours = rows.Min(r => r.Hours);
            var fMin = (decimal)rows.Min(r => r.Fare[0]);
            var fMax = (decimal)rows.Max(r => r.Fare[1]);
            var ops = string.Join(" / ", rows.Select(r => r.Operator).Distinct());
            var note = string.Join(" ", rows.Select(r => r.Note).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct());
            var seasonal = rows.All(r => r.Months != null) && date == null
                ? " Seasonal service: check dates before planning." : "";

            if (e.Mode == "flight" && _net.Airports.TryGetValue(e.From, out var depAp) && _net.Airports.TryGetValue(e.To, out var arrAp))
            {
                opt.Steps.Add(TransferStep(e.From, depAp, toAirport: true));
                opt.Steps.Add(new RouteStep
                {
                    Kind = "flight",
                    Title = $"Fly {depAp.Code} to {arrAp.Code}",
                    From = depAp.Name,
                    To = arrAp.Name,
                    Hours = hours + AirportTimeHours,
                    FareMin = fMin,
                    FareMax = fMax,
                    Operator = ops,
                    Note = $"{FormatHours(hours)} in the air plus about {AirportTimeHours:0} h at the airport. " + note,
                    Links = BookingLinks.ForGroup(_net, rows, e.From, e.To, date)
                });
                opt.Steps.Add(TransferStep(e.To, arrAp, toAirport: false));
                titleParts.Add($"Fly to {e.To}");
                opt.Modes.Add("flight");
            }
            else
            {
                var kind = e.Mode;
                opt.Steps.Add(new RouteStep
                {
                    Kind = kind,
                    Title = $"{Verb(kind)} to {e.To}",
                    From = e.From,
                    To = e.To,
                    Hours = hours + (i > 0 ? ConnectionBufferHours : 0),
                    FareMin = fMin,
                    FareMax = fMax,
                    Operator = ops,
                    Note = (note + seasonal).Trim(),
                    Links = BookingLinks.ForGroup(_net, rows, e.From, e.To, date)
                });
                titleParts.Add($"{Verb(kind)} to {e.To}");
                opt.Modes.Add(kind);
            }
            if (i == 0) opt.Cities.Add(e.From);
            opt.Cities.Add(e.To);
        }
        opt.Title = string.Join(", ", titleParts.Select((t, i) => i == 0 ? t : char.ToLowerInvariant(t[0]) + t[1..]));
        opt.Hours = Math.Round(opt.Steps.Sum(s => s.Hours), 2);
        opt.FareMin = opt.Steps.Sum(s => s.FareMin);
        opt.FareMax = opt.Steps.Sum(s => s.FareMax);
        return opt;
    }

    private RouteStep TransferStep(string city, AirportInfo ap, bool toAirport) => new()
    {
        Kind = "taxi",
        Title = toAirport ? $"Taxi to {ap.Name}" : $"Taxi from {ap.Name} into {city}",
        From = toAirport ? city : ap.Name,
        To = toAirport ? ap.Name : city,
        Hours = ap.TransferMin / 60.0,
        FareMin = (decimal)ap.TransferFare[0],
        FareMax = (decimal)ap.TransferFare[1],
        Operator = "Careem / inDrive / airport taxi",
        Note = "Whole-car fare shown per person; split it if you travel together.",
        Links = _net.Providers.TryGetValue("careem", out var c) ? new() { new BookingLink { Label = "Open " + c.Name, Url = c.Url } } : new()
    };

    private RouteOption BuildDrive(CityPoint a, CityPoint b, RoadInfo d, int travellers)
    {
        var car = _net.Car;
        var hours = d.Hours * 1.15 + Math.Floor(d.Hours / 4) * 0.5;           // real-world pace plus rest stops
        var self = d.DistanceKm / car.KmPerLitre * car.PetrolPkrPerLitre + d.DistanceKm * car.ExtraPkrPerKm;
        var hireMin = d.DistanceKm * car.HirePkrPerKm[0];
        var hireMax = d.DistanceKm * car.HirePkrPerKm[1];
        var vehicles = Math.Ceiling(travellers / (double)car.SeatsPerVehicle);
        var min = (decimal)(Math.Min(self, hireMin) * vehicles / travellers);
        var max = (decimal)(Math.Max(self, hireMax) * vehicles / travellers);
        var step = new RouteStep
        {
            Kind = "car",
            Title = $"Drive to {b.Name}",
            From = a.Name,
            To = b.Name,
            Hours = Math.Round(hours, 2),
            FareMin = Math.Round(min),
            FareMax = Math.Round(max),
            Operator = "Private car, or a hired car with driver",
            Note = $"About {d.DistanceKm:0} km by road. Lower figure is fuel and tolls in your own car; higher is a hired car with driver. Cost is split across {travellers} traveller(s). Mountain roads can be much slower than shown.",
            Links = new() { new BookingLink { Label = "Open route on OpenStreetMap", Url = $"https://www.openstreetmap.org/directions?engine=fossgis_osrm_car&route={a.Lat.ToString(System.Globalization.CultureInfo.InvariantCulture)}%2C{a.Lon.ToString(System.Globalization.CultureInfo.InvariantCulture)}%3B{b.Lat.ToString(System.Globalization.CultureInfo.InvariantCulture)}%2C{b.Lon.ToString(System.Globalization.CultureInfo.InvariantCulture)}" } }
        };
        return new RouteOption
        {
            Title = $"Drive to {b.Name}",
            IsDrive = true,
            Modes = new() { "car" },
            Cities = new() { a.Name, b.Name },
            Steps = new() { step },
            Hours = step.Hours,
            FareMin = step.FareMin,
            FareMax = step.FareMax
        };
    }

    // An option is hidden when a rival is no slower AND costs no more than 15% extra: showing the slower one adds nothing.
    private static List<RouteOption> RemoveDominated(List<RouteOption> all)
    {
        decimal Mid(RouteOption o) => (o.FareMin + o.FareMax) / 2;
        return all.Where(o => !all.Any(p => !ReferenceEquals(p, o)
                && p.Hours <= o.Hours && Mid(p) <= Mid(o) * DominanceTolerance
                && (p.Hours < o.Hours || Mid(p) < Mid(o)))).ToList();
    }

    private static List<RouteOption> RemoveDuplicates(List<RouteOption> all) =>
        all.GroupBy(o => o.Title, StringComparer.OrdinalIgnoreCase).Select(g => g.OrderBy(o => o.Hours).First()).ToList();

    private static string Verb(string kind) => kind switch
    {
        "bus" => "Bus",
        "train" => "Train",
        "flight" => "Fly",
        "local" => "Taxi",
        _ => "Travel"
    };

    public static string FormatHours(double h)
    {
        var mins = (int)Math.Round(h * 60);
        return mins < 60 ? $"{mins} min" : mins % 60 == 0 ? $"{mins / 60} h" : $"{mins / 60} h {mins % 60} min";
    }

    public static double Haversine(CityPoint a, CityPoint b)
    {
        static double R(double x) => x * Math.PI / 180;
        var dLat = R(b.Lat - a.Lat); var dLon = R(b.Lon - a.Lon);
        var h = Math.Pow(Math.Sin(dLat / 2), 2) + Math.Cos(R(a.Lat)) * Math.Cos(R(b.Lat)) * Math.Pow(Math.Sin(dLon / 2), 2);
        return 6371 * 2 * Math.Atan2(Math.Sqrt(h), Math.Sqrt(1 - h));
    }
}
