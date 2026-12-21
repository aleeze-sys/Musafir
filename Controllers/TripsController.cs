using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using musafir.Models;
using musafir.Repositories;
using musafir.Repositories.Interfaces;
using musafir.Services;
using musafir.Services.Transport;
using System.Security.Claims;

namespace musafir.Controllers
{
    [Authorize]
    public class TripsController : Controller
    {
        private readonly ICityRepository _cities;
        private readonly ITripRepository _trips;
        private readonly IFareRepository _fares;
        private readonly RoadRoutingService _routing;
        private readonly RouteFinder _finder;
        private readonly TransportNetwork _network;

        public TripsController(ICityRepository cities, ITripRepository trips, IFareRepository fares, RoadRoutingService routing,
                               RouteFinder finder, TransportNetwork network)
        {
            _cities = cities;
            _trips = trips;
            _fares = fares;
            _routing = routing;
            _finder = finder;
            _network = network;
        }

        [AllowAnonymous]
        public IActionResult Plan()
        {
            ViewBag.LastTripTitle = HttpContext.Session.GetString("LastTripTitle");
            return View();
        }

        public IActionResult Compare()
        {
            ViewBag.LastSavedTripId = HttpContext.Session.GetInt32("LastSavedTripId");
            return View();
        }

        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> Cities(string? q)
        {
            var cities = string.IsNullOrWhiteSpace(q)
                ? await _cities.GetAllAsync()
                : await _cities.SearchAsync(q);
            return Json(cities);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int tripId) =>
            await _trips.DeleteForUserAsync(tripId, CurrentUserId()) ? Ok() : NotFound();

        [HttpGet]
        public async Task<IActionResult> Mine()
        {
            var trips = await _trips.ListForUserAsync(CurrentUserId());
            return Json(trips);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(SaveTripRequest request)
        {
            var (error, stopIds) = ValidateItinerary(request);
            if (error != null) return BadRequest(new { message = error });

            var neededIds = stopIds.Append(request.OriginCityId).Append(request.DestinationCityId);
            var known = await _cities.GetByIdsAsync(neededIds);
            if (known.Count != neededIds.Distinct().Count())
            {
                return BadRequest(new { message = "One of the selected cities is no longer available." });
            }

            var origin = known.First(city => city.Id == request.OriginCityId);
            var destination = known.First(city => city.Id == request.DestinationCityId);
            var tripId = await _trips.CreateAsync(
                CurrentUserId(),
                $"{origin.Name} to {destination.Name}",
                origin.Id,
                destination.Id,
                request.TravelDate,
                request.Travellers,
                stopIds);

            HttpContext.Session.SetInt32("LastSavedTripId", tripId);
            HttpContext.Session.SetString("LastTripTitle", $"{origin.Name} to {destination.Name}");
            return Json(new { tripId, message = "Trip saved." });
        }

        /// <summary>Search only. Nothing is written to the database; the person can save the trip afterwards.</summary>
        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> FindRoutes(SaveTripRequest request)
        {
            var (error, stopIds) = ValidateItinerary(request);
            if (error != null) return BadRequest(new { message = error });

            var ids = new List<int> { request.OriginCityId };
            ids.AddRange(stopIds);
            ids.Add(request.DestinationCityId);
            var known = await _cities.GetByIdsAsync(ids);
            if (known.Count != ids.Distinct().Count())
                return BadRequest(new { message = "One of the selected cities is no longer available." });

            var ordered = ids.Select(id => known.First(c => c.Id == id)).ToList();
            var result = await BuildResultAsync(ordered, request.Travellers, request.TravelDate, HttpContext.RequestAborted);
            return Json(result);
        }

        /// <summary>Re-runs the search for a saved trip (used by the Compare page) and refreshes its stored best options.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CompareFares(int tripId)
        {
            if (tripId <= 0)
                tripId = HttpContext.Session.GetInt32("LastSavedTripId") ?? 0;

            var trip = await _trips.GetForUserAsync(tripId, CurrentUserId());
            if (trip == null)
            {
                return NotFound(new { message = "That trip could not be found." });
            }

            var ids = new List<int> { trip.OriginCityId };
            ids.AddRange(trip.Stops.OrderBy(x => x.StopOrder).Select(x => x.CityId));
            ids.Add(trip.DestinationCityId);
            var known = await _cities.GetByIdsAsync(ids);
            var ordered = ids.Where(id => known.Any(c => c.Id == id)).Select(id => known.First(c => c.Id == id)).ToList();

            var result = await BuildResultAsync(ordered, trip.Travellers, trip.TravelDate, HttpContext.RequestAborted);

            // Keep the FareQuotes table useful: store the best option of every section.
            var quotes = result.Sections.Where(s => s.Options.Count > 0).Select(s => s.Options[0]).Select(o => new FareQuote
            {
                TripId = trip.Id,
                Mode = Trim(o.Title, 40),
                EstimatedFarePkr = Math.Round((o.FareMin + o.FareMax) / 2),
                DurationHours = (decimal)Math.Round(o.Hours, 1),
                Notes = Trim($"Estimated PKR {o.FareMin:N0} to {o.FareMax:N0} per person. Not a live quote.", 300)
            }).ToList();
            await _fares.ReplaceForTripAsync(trip.Id, quotes);

            HttpContext.Session.SetInt32("LastComparedTripId", trip.Id);
            result.TripId = trip.Id;
            return Json(result);
        }

        // ------------------------------------------------------------------------------------------------

        private async Task<RouteSearchResult> BuildResultAsync(List<City> ordered, int travellers, DateTime? date, CancellationToken ct)
        {
            var all = await _cities.GetAllAsync();
            var points = all.ToDictionary(c => c.Name, c => new CityPoint(c.Name, c.Latitude, c.Longitude), StringComparer.OrdinalIgnoreCase);
            var result = new RouteSearchResult
            {
                Origin = ordered.First().Name,
                Destination = ordered.Last().Name,
                Travellers = travellers,
                TravelDate = date,
                NetworkReviewed = _network.Data.LastReviewed
            };

            for (var i = 0; i < ordered.Count - 1; i++)
            {
                var a = points[ordered[i].Name]; var b = points[ordered[i + 1].Name];
                RoadInfo? drive = null;
                var airKm = RouteFinder.Haversine(a, b);
                if (airKm <= 1500)
                {
                    var road = await _routing.GetRouteAsync(new[] { (a.Name, a.Lat, a.Lon), (b.Name, b.Lat, b.Lon) }, ct);
                    var leg = road.FirstOrDefault();
                    if (leg != null) drive = new RoadInfo(leg.DistanceKm, leg.DurationHours, leg.Source.StartsWith("OSRM", StringComparison.OrdinalIgnoreCase));
                }
                result.Sections.Add(_finder.Find(a, b, points, travellers, date, drive));
            }

            var best = result.Sections.Select(s => s.Options.FirstOrDefault()).ToList();
            if (result.Sections.Count > 1 && best.All(o => o != null))
            {
                result.Summary = new RouteSummary
                {
                    Title = string.Join(", then ", best.Select(o => o!.Title)),
                    FareMin = best.Sum(o => o!.FareMin),
                    FareMax = best.Sum(o => o!.FareMax),
                    Hours = best.Sum(o => o!.Hours)
                };
            }

            var destName = ordered.Last().Name;
            result.Stays = new StayLinks
            {
                City = destName,
                CityId = ordered.Last().Id,
                BookingUrl = BookingLinks.HotelSearch(destName, date),
                GoogleUrl = BookingLinks.GoogleHotels(destName)
            };
            return result;
        }

        private static (string? Error, List<int> StopIds) ValidateItinerary(SaveTripRequest request)
        {
            var stopIds = new List<int>();
            if (request.OriginCityId <= 0 || request.DestinationCityId <= 0)
                return ("Choose a starting city and a destination.", stopIds);
            if (request.OriginCityId == request.DestinationCityId)
                return ("The destination must be a different city.", stopIds);

            var stopValues = (request.StopCityIds ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (stopValues.Length > 3)
                return ("You can add up to three intermediate stops.", stopIds);

            foreach (var value in stopValues)
            {
                if (!int.TryParse(value, out var id) || id <= 0)
                    return ("Choose a valid city for every intermediate stop.", stopIds);
                stopIds.Add(id);
            }
            if (stopIds.Distinct().Count() != stopIds.Count)
                return ("A city can only appear once in the itinerary.", stopIds);
            if (request.Travellers < 1 || request.Travellers > 12)
                return ("Travellers must be between 1 and 12.", stopIds);
            if (stopIds.Contains(request.OriginCityId) || stopIds.Contains(request.DestinationCityId))
                return ("A stop cannot be the same as the start or the destination.", stopIds);
            return (null, stopIds);
        }

        private static string Trim(string s, int max) => s.Length <= max ? s : s[..max];

        private string CurrentUserId()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? throw new InvalidOperationException("A signed-in user is required.");
        }
    }

    public sealed class RouteSearchResult
    {
        public int TripId { get; set; }
        public string Origin { get; set; } = "";
        public string Destination { get; set; } = "";
        public int Travellers { get; set; }
        public DateTime? TravelDate { get; set; }
        public string NetworkReviewed { get; set; } = "";
        public List<RouteSection> Sections { get; set; } = new();
        public RouteSummary? Summary { get; set; }
        public StayLinks? Stays { get; set; }
        public string Disclaimer { get; set; } =
            "Fares and durations are planning estimates from our Pakistan route table, not live tickets. Flights and mountain roads change with weather. Confirm with the operator before you travel.";
    }

    public sealed class RouteSummary { public string Title { get; set; } = ""; public decimal FareMin { get; set; } public decimal FareMax { get; set; } public double Hours { get; set; } }
    public sealed class StayLinks { public string City { get; set; } = ""; public int CityId { get; set; } public string BookingUrl { get; set; } = ""; public string GoogleUrl { get; set; } = ""; }
}
