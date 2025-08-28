using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SecureBankMvc.Controllers
{
    [Authorize]
    public class UserProfileController : Controller
    {
        public IActionResult Profile()
        {
            var name = User.Identity?.Name ?? "User";
            ViewData["Message"] = $"Welcome, {name}! Here is your profile.";
            return View();
        }
    }
}
