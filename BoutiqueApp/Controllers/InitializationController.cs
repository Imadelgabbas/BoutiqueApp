using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Services;

namespace BoutiqueApp.Controllers
{
    public class InitializationController : Controller
    {
        private readonly CategorySeederService _categorySeeder;
        private readonly SubcategoryInitializerService _subcategoryInitializer;
        private readonly ILogger<InitializationController> _logger;

        public InitializationController(
            CategorySeederService categorySeeder,
            SubcategoryInitializerService subcategoryInitializer,
            ILogger<InitializationController> logger)
        {
            _categorySeeder = categorySeeder;
            _subcategoryInitializer = subcategoryInitializer;
            _logger = logger;
        }

        // GET: Initialization/Index (Admin only)
        public IActionResult Index()
        {
            if (HttpContext.Session.GetString("UserRole") != "Admin")
            {
                return RedirectToAction("Login", "Users");
            }

            return View();
        }

        // POST: Initialization/SeedCategories (Admin only)
        [HttpPost]
        public async Task<IActionResult> SeedCategories()
        {
            if (HttpContext.Session.GetString("UserRole") != "Admin")
            {
                return RedirectToAction("Login", "Users");
            }

            try
            {
                _logger.LogInformation("Admin initiating category seeding...");
                await _categorySeeder.SeedCategoriesAsync();
                TempData["Success"] = "Catégories créées avec succès!";
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error seeding categories");
                TempData["Error"] = $"Erreur: {ex.Message}";
                return RedirectToAction("Index");
            }
        }

        // POST: Initialization/InitializeSubcategories (Admin only)
        [HttpPost]
        public async Task<IActionResult> InitializeSubcategories()
        {
            if (HttpContext.Session.GetString("UserRole") != "Admin")
            {
                return RedirectToAction("Login", "Users");
            }

            try
            {
                _logger.LogInformation("Admin initiating subcategory initialization...");
                await _subcategoryInitializer.InitializeSubcategoriesAsync();
                TempData["Success"] = "Sous-catégories créées avec succès!";
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error initializing subcategories");
                TempData["Error"] = $"Erreur: {ex.Message}";
                return RedirectToAction("Index");
            }
        }
    }
}
