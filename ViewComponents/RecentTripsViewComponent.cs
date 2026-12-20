using Microsoft.AspNetCore.Mvc;
using musafir.Repositories.Interfaces;
using System.Security.Claims;

namespace musafir.ViewComponents
{
    public class RecentTripsViewComponent : ViewComponent
    {
        private readonly ITripRepository _trips;

        public RecentTripsViewComponent(ITripRepository trips)
        {
            _trips = trips;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            var userId = HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
                return View("Default", Array.Empty<musafir.Models.Trip>());

            var trips = await _trips.ListForUserAsync(userId);
            return View("Default", trips.Take(3).ToList());
        }
    }
}
