using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using musafir.Data;
using musafir.Repositories;
using musafir.Repositories.Interfaces;
using System.Security.Claims;

namespace musafir.Controllers
{
    [Authorize]
    public class DashboardController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ITripRepository _trips;

        public DashboardController(UserManager<ApplicationUser> userManager, ITripRepository trips)
        {
            _userManager = userManager;
            _trips = trips;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            ViewBag.FullName = !string.IsNullOrWhiteSpace(user?.FullName)
                ? user.FullName
                : "traveller";

            return View();
        }

        [HttpGet]
        public async Task<IActionResult> Summary()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? throw new InvalidOperationException("A signed-in user is required.");
            var trips = await _trips.ListForUserAsync(userId);
            return Json(new { count = trips.Count, trips });
        }
    }
}
