using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using musafir.Repositories;
using musafir.Repositories.Interfaces;
using musafir.Services;

namespace musafir.Controllers
{
    [Authorize]
    public class ExploreController : Controller
    {
        private readonly ICityRepository _cities;
        private readonly IPlaceRepository _places;
        private readonly TravelDataService _travelData;
        private readonly DestinationImageService _images;

        public ExploreController(ICityRepository cities, IPlaceRepository places, TravelDataService travelData, DestinationImageService images)
        {
            _cities = cities;
            _places = places;
            _travelData = travelData;
            _images = images;
        }

        public IActionResult Directory()
        {
            return View();
        }

        [Authorize]
        public IActionResult Stays()
        {
            return View();
        }


        /// <summary>Real photo for a destination from Wikipedia. Public so the home page can use it before login.</summary>
        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> PlaceImage(string name, CancellationToken cancellationToken)
        {
            var image = await _images.GetAsync(name, cancellationToken);
            if (image == null) return NotFound();
            Response.Headers.CacheControl = "public,max-age=86400";
            return Json(new { url = image.Url, source = image.SourcePage });
        }

        [HttpGet]
        public async Task<IActionResult> Hotels(int cityId, CancellationToken cancellationToken)
        {
            var city = await _cities.GetByIdAsync(cityId);
            if (city == null) return NotFound(new { message = "Choose a valid Pakistani city." });
            var stays = await _travelData.GetStaysAsync(city, cancellationToken);
            return Json(new
            {
                city = city.Name,
                source = "OpenStreetMap contributors",
                bookingUrl = musafir.Services.Transport.BookingLinks.HotelSearch(city.Name, null),
                googleUrl = musafir.Services.Transport.BookingLinks.GoogleHotels(city.Name),
                stays
            });
        }

        [HttpGet]
        public async Task<IActionResult> Weather(int cityId, CancellationToken cancellationToken)
        {
            var city = await _cities.GetByIdAsync(cityId);
            if (city == null) return NotFound(new { message = "Choose a valid Pakistani city." });
            var weather = await _travelData.GetWeatherAsync(city, cancellationToken);
            if (weather == null) return StatusCode(503, new { message = "Weather data is temporarily unavailable." });
            return Json(weather);
        }

        [HttpGet]
        public async Task<IActionResult> Nearby(int cityId, CancellationToken cancellationToken)
        {
            var city = await _cities.GetByIdAsync(cityId);
            if (city == null) return NotFound(new { message = "Choose a valid Pakistani city." });
            var places = await _travelData.GetNearbyAsync(city, cancellationToken);
            return Json(new { city = city.Name, source = "OpenStreetMap contributors", places });
        }

        [HttpGet]
        public async Task<IActionResult> Places(int cityId)
        {
            var city = await _cities.GetByIdAsync(cityId);
            if (city == null)
            {
                return NotFound(new { message = "Choose a city from the list." });
            }

            var places = await _places.GetByCityAsync(cityId);
            return Json(new
            {
                city,
                attractions = places.Where(place => place.Kind == "attraction"),
                services = places.Where(place => place.Kind == "service")
            });
        }
    }
}
