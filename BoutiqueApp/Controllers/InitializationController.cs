using Microsoft.AspNetCore.Mvc;

namespace BoutiqueApp.Controllers
{
    public class InitializationController : Controller
    {
        // This legacy route is intentionally disabled.
        public IActionResult Index()
        {
            return RedirectToAction("Index", "Admin");
        }

        [HttpGet]
        public IActionResult SeedNow(string? key)
        {
            return NotFound();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SeedCategories()
        {
            return NotFound();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SeedStoreData()
        {
            return NotFound();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult InitializeSubcategories()
        {
            return NotFound();
        }
    }
}
