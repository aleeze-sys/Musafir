using musafir.Models;

namespace musafir.Services;

public static class FareEstimator
{
    // Planning assumptions only. These are not operator or airline quotes.
    // Keep assumptions visible in the UI and revisit them before a public launch.
    private const double BusBoardingBasePkr = 500;
    private const double BusPerKmPerPerson = 3.5;
    private const double CarFuelPricePerLitrePkr = 280;
    private const double CarKmPerLitre = 11;
    private const double CarMaintenancePerKmPkr = 8;
    private const double CarTollAllowancePerKmPkr = 1.2;
    private const double FlightBasePkr = 6500;
    private const double FlightPerAirKmPkr = 38;
    private const double FlightCruiseKmh = 700;
    private const double AirportBufferHours = 2.5;

    public static FareComparison Estimate(Trip trip, IReadOnlyList<RoadLegResult> roadLegs)
    {
        var points = new List<(string Name, double Lat, double Lon)> { (trip.OriginName, trip.OriginLatitude, trip.OriginLongitude) };
        points.AddRange(trip.Stops.OrderBy(s => s.StopOrder).Select(s => (s.CityName, s.Latitude, s.Longitude)));
        points.Add((trip.DestinationName, trip.DestinationLatitude, trip.DestinationLongitude));
        var legs = new List<RouteLeg>();
        var totals = new Dictionary<string, (double Fare, double Hours)> { ["Bus"] = (0, 0), ["Flight"] = (0, 0), ["Car"] = (0, 0) };
        var travellers = Math.Max(1, trip.Travellers); double totalRoadKm = 0;
        for (var i = 0; i < points.Count - 1; i++)
        {
            var from = points[i]; var to = points[i + 1];
            var road = roadLegs[i]; var roadKm = road.DistanceKm; var roadHours = road.DurationHours;
            var airKm = HaversineKm(from.Lat, from.Lon, to.Lat, to.Lon); totalRoadKm += roadKm;
            var busFare = (BusBoardingBasePkr + roadKm * BusPerKmPerPerson) * travellers;
            var busHours = roadHours + 0.5; // scheduled stops / terminal handling allowance
            var flightFare = (FlightBasePkr + airKm * FlightPerAirKmPkr) * travellers;
            var flightHours = airKm / FlightCruiseKmh + AirportBufferHours;
            var carFare = roadKm / CarKmPerLitre * CarFuelPricePerLitrePkr + roadKm * (CarMaintenancePerKmPkr + CarTollAllowancePerKmPkr);
            var carHours = roadHours;
            var options = new List<LegFareOption>
            {
                new(){Mode="Bus",EstimatedFarePkr=Money(busFare),DurationHours=Hours(busHours),Notes="Indicative per-person coach estimate using PKR 500 boarding allowance plus PKR 3.50/km. This is a planning assumption, not a current operator fare."},
                new(){Mode="Flight",EstimatedFarePkr=Money(flightFare),DurationHours=Hours(flightHours),Notes="Indicative air-distance model using a PKR 6,500 base plus PKR 38/air-km and airport buffer. Not a live airline fare or proof that a direct flight operates."},
                new(){Mode="Private car",EstimatedFarePkr=Money(carFare),DurationHours=Hours(carHours),Notes="One-vehicle estimate using assumed petrol at PKR 280/litre and 11 km/litre, plus maintenance and toll allowance. Excludes driver, parking and overnight costs; update the assumption when fuel prices change."}
            };
            var cheapest = options.OrderBy(x => x.EstimatedFarePkr).First(); var fastest = options.OrderBy(x => x.DurationHours).First();
            cheapest.IsCheapest = true; fastest.IsFastest = true;
            legs.Add(new RouteLeg { From = from.Name, To = to.Name, DistanceKm = roadKm, AirDistanceKm = Math.Round(airKm, 1), DurationHours = Math.Round(roadHours, 1), RouteSource = road.Source, MapUrl = $"https://www.openstreetmap.org/directions?engine=fossgis_osrm_car&route={from.Lat.ToString(System.Globalization.CultureInfo.InvariantCulture)}%2C{from.Lon.ToString(System.Globalization.CultureInfo.InvariantCulture)}%3B{to.Lat.ToString(System.Globalization.CultureInfo.InvariantCulture)}%2C{to.Lon.ToString(System.Globalization.CultureInfo.InvariantCulture)}", Options = options, BestChoice = cheapest.Mode, BestFarePkr = cheapest.EstimatedFarePkr, BestChoiceReason = $"Lowest planning estimate. {fastest.Mode} has the shortest modelled duration. Road source: {road.Source}." });
            totals["Bus"] = (totals["Bus"].Fare + busFare, totals["Bus"].Hours + busHours);
            totals["Flight"] = (totals["Flight"].Fare + flightFare, totals["Flight"].Hours + flightHours);
            totals["Car"] = (totals["Car"].Fare + carFare, totals["Car"].Hours + carHours);
        }
        return new FareComparison { TripId = trip.Id, Origin = trip.OriginName, Destination = trip.DestinationName, Travellers = travellers, DistanceKm = Math.Round(totalRoadKm, 1), Legs = legs, Quotes = totals.Select(x => new FareQuote { Mode = x.Key, EstimatedFarePkr = Money(x.Value.Fare), DurationHours = Hours(x.Value.Hours), Notes = "Planning estimate only, not a live ticket quote. Confirm directly with the provider." }).ToList() };
    }
    private static decimal Money(double v) => Math.Round((decimal)v, 0);
    private static decimal Hours(double v) => Math.Round((decimal)v, 1);
    private static double HaversineKm(double a, double b, double c, double d) { static double R(double x) => x * Math.PI / 180; var dl = R(c - a); var dn = R(d - b); var x = Math.Pow(Math.Sin(dl / 2), 2) + Math.Cos(R(a)) * Math.Cos(R(c)) * Math.Pow(Math.Sin(dn / 2), 2); return 6371 * 2 * Math.Atan2(Math.Sqrt(x), Math.Sqrt(1 - x)); }
}
