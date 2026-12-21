using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using musafir.Models;
using musafir.Repositories.Interfaces;

namespace musafir.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly ICityRepository _cities;

        public HomeController(ILogger<HomeController> logger, ICityRepository cities)
        {
            _logger = logger;
            _cities = cities;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.FeaturedCities = (await _cities.GetAllAsync()).Take(6).ToList();
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
