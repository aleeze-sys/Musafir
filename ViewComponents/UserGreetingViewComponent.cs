using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using musafir.Data;

namespace musafir.ViewComponents
{
    public class UserGreetingViewComponent : ViewComponent
    {
        private readonly UserManager<ApplicationUser> _userManager;

        public UserGreetingViewComponent(UserManager<ApplicationUser> userManager)
        {
            _userManager = userManager;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            var user = await _userManager.GetUserAsync(HttpContext.User);
            var name = !string.IsNullOrWhiteSpace(user?.FullName)
                ? user.FullName
                : user?.UserName ?? "traveller";
            return View("Default", name);
        }
    }
}
