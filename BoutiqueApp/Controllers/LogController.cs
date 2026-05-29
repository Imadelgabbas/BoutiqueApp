using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Utilities;

namespace BoutiqueApp.Controllers
{
    public class LogController : Controller
    {
        public LogController()
        {
        }

        // GET: Log (Admin only)
        public IActionResult Index(string? entite, DateTime? dateDebut, DateTime? dateFin)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            return RedirectToAction("Index", "Admin");
        }
    }
}
