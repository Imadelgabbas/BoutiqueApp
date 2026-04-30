using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Services;
using BoutiqueApp.Utilities;

namespace BoutiqueApp.Controllers
{
    public class InitializationController : Controller
    {
        private const string TemporarySeedKey = "seed12345";
        private readonly CategorySeederService _categorySeeder;
        private readonly StoreInitializationService _storeInitializationService;
        private readonly SubcategoryInitializerService _subcategoryInitializer;
        private readonly ILogger<InitializationController> _logger;

        public InitializationController(
            CategorySeederService categorySeeder,
            StoreInitializationService storeInitializationService,
            SubcategoryInitializerService subcategoryInitializer,
            ILogger<InitializationController> logger)
        {
            _categorySeeder = categorySeeder;
            _storeInitializationService = storeInitializationService;
            _subcategoryInitializer = subcategoryInitializer;
            _logger = logger;
        }

        // GET: Initialization/Index (Admin only)
        public IActionResult Index()
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            return View();
        }

        // GET: Initialization/SeedNow?key=seed12345
        [HttpGet]
        public async Task<IActionResult> SeedNow(string? key)
        {
            if (!string.Equals(key, TemporarySeedKey, StringComparison.Ordinal))
            {
                _logger.LogWarning("Unauthorized temporary seed attempt on /Initialization/SeedNow.");
                return NotFound();
            }

            try
            {
                _logger.LogInformation("Temporary seed route invoked on /Initialization/SeedNow.");
                var result = await _storeInitializationService.EnsureStoreDataAsync();

                var response =
                    $"SUCCESS: Store initialization completed. Produits={result.ProductCount}; Categories={result.CategoryCount}; SeededProducts={result.SeededProducts}; SeededCategories={result.SeededCategories}";

                return Content(response, "text/plain");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Temporary seed route failed on /Initialization/SeedNow.");
                return StatusCode(500, $"ERROR: {ex.Message}");
            }
        }

        // POST: Initialization/SeedCategories (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SeedCategories()
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            try
            {
                _logger.LogInformation("Admin initiating category seeding...");
                await _categorySeeder.SeedCategoriesAsync();
                TempData["Success"] = "Categories creees avec succes!";
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error seeding categories");
                TempData["Error"] = $"Erreur: {ex.Message}";
                return RedirectToAction("Index");
            }
        }

        // POST: Initialization/SeedStoreData (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SeedStoreData()
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            try
            {
                _logger.LogInformation("Admin initiating store data initialization...");
                var result = await _storeInitializationService.EnsureStoreDataAsync();
                TempData["Success"] =
                    $"Initialisation terminee. Produits: {result.ProductCount}, categories: {result.CategoryCount}.";
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error initializing store data");
                TempData["Error"] = $"Erreur: {ex.Message}";
                return RedirectToAction("Index");
            }
        }

        // POST: Initialization/InitializeSubcategories (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> InitializeSubcategories()
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            try
            {
                _logger.LogInformation("Admin initiating subcategory initialization...");
                await _subcategoryInitializer.InitializeSubcategoriesAsync();
                TempData["Success"] = "Sous-categories creees avec succes!";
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
