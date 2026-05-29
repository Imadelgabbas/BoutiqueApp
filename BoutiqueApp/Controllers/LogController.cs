using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;

namespace BoutiqueApp.Controllers
{
    public class LogController : Controller
    {
        private readonly ILogService _logService;

        public LogController(ILogService logService)
        {
            _logService = logService;
        }

        // GET: Log (Admin only)
        public async Task<IActionResult> Index(
            string? entite, 
            DateTime? dateDebut, 
            DateTime? dateFin)
        {
            if (!RolePermissions.CanAccessAdmin(
                HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var logs = await _logService.GetAllAsync();

            if (!string.IsNullOrEmpty(entite))
            {
                logs = logs.Where(l => l.Entite == entite).ToList();
                ViewBag.Entite = entite;
            }

            if (dateDebut.HasValue && dateFin.HasValue)
            {
                logs = logs.Where(l =>
                    l.DateAction >= dateDebut.Value &&
                    l.DateAction <= dateFin.Value.AddDays(1)).ToList();
                ViewBag.DateDebut = dateDebut.Value.ToString("yyyy-MM-dd");
                ViewBag.DateFin = dateFin.Value.ToString("yyyy-MM-dd");
            }

            return View(logs);
        }
    }
}