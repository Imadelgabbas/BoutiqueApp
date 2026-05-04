using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using BoutiqueApp.Data;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;

namespace BoutiqueApp.Controllers
{
    public class ProduitsController : Controller
    {
        private readonly IProduitService _produitService;
        private readonly ICategorieService _categorieService;
        private readonly ILogService _logService;
        private readonly IWishlistService _wishlistService;
        private readonly ILogger<ProduitsController> _logger;
        private readonly MongoDbSettings _mongoSettings;

        public ProduitsController(
            IProduitService produitService,
            ICategorieService categorieService,
            ILogService logService,
            IWishlistService wishlistService,
            ILogger<ProduitsController> logger,
            IOptions<MongoDbSettings> mongoOptions)
        {
            _produitService = produitService;
            _categorieService = categorieService;
            _logService = logService;
            _wishlistService = wishlistService;
            _logger = logger;
            _mongoSettings = mongoOptions.Value;
        }

        // GET: Produits
        public async Task<IActionResult> Index(string? categorie, string? search)
        {
            try
            {
                List<Produit> produits;

                if (!string.IsNullOrEmpty(search))
                {
                    produits = await _produitService.SearchAsync(search);
                    ViewBag.Search = search;
                }
                else if (!string.IsNullOrEmpty(categorie))
                {
                    // Check if filtering by main category or subcategory
                    produits = await _produitService.GetByCategorieAsync(categorie);
                    
                    // If no products found, try filtering by subcategory
                    if (!produits.Any())
                    {
                        produits = await _produitService.GetBySousCategorieAsync(categorie);
                    }
                    
                    ViewBag.Categorie = categorie;
                }
                else
                {
                    produits = await _produitService.GetAllAsync();
                }

                produits = produits.Where(p => p.Actif).ToList();
                
                // Load categories for filter
                var mainCategories = await _categorieService.GetMainCategoriesAsync();
                ViewBag.MainCategories = mainCategories;
                
                // Load subcategories for each main category
                var categorySubcategoriesMap = new Dictionary<string, List<Categorie>>();
                foreach (var mainCat in mainCategories)
                {
                    var subs = await _categorieService.GetSubCategoriesAsync(mainCat.Id ?? "");
                    categorySubcategoriesMap[mainCat.Id ?? ""] = subs;
                }
                ViewBag.CategorySubcategories = categorySubcategoriesMap;
                await PopulateWishlistStateAsync();
                
                return View(produits);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error loading Produits/Index. categorie={Categorie}, search={Search}, ConnectionString={ConnectionString}, DatabaseName={DatabaseName}",
                    categorie,
                    search,
                    MaskConnectionString(_mongoSettings.ConnectionString),
                    _mongoSettings.DatabaseName);

                TempData["Error"] = "Le catalogue est temporairement indisponible. Veuillez rÃ©essayer plus tard.";
                ViewBag.Categorie = categorie;
                ViewBag.Search = search;
                ViewBag.MainCategories = new List<Categorie>();
                ViewBag.CategorySubcategories = new Dictionary<string, List<Categorie>>();
                ViewBag.WishlistProductIds = Array.Empty<string>();

                return View(new List<Produit>());
            }
        }

        // GET: Produits/Details/5
        public async Task<IActionResult> Details(string id)
        {
            var produit = await _produitService.GetByIdAsync(id);
            if (produit == null)
            {
                return NotFound();
            }
            return View(produit);
        }

        // GET: Produits/Promotions
        public async Task<IActionResult> Promotions()
        {
            try
            {
                var produits = await _produitService.GetPromotionsAsync();
                
                // Load categories for filter
                var mainCategories = await _categorieService.GetMainCategoriesAsync();
                ViewBag.MainCategories = mainCategories;
                
                // Load subcategories for each main category
                var categorySubcategoriesMap = new Dictionary<string, List<Categorie>>();
                foreach (var mainCat in mainCategories)
                {
                    var subs = await _categorieService.GetSubCategoriesAsync(mainCat.Id ?? "");
                    categorySubcategoriesMap[mainCat.Id ?? ""] = subs;
                }
                ViewBag.CategorySubcategories = categorySubcategoriesMap;
                await PopulateWishlistStateAsync();
                
                return View("Index", produits);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error loading Produits/Promotions. ConnectionString={ConnectionString}, DatabaseName={DatabaseName}",
                    MaskConnectionString(_mongoSettings.ConnectionString),
                    _mongoSettings.DatabaseName);

                TempData["Error"] = "Les promotions sont temporairement indisponibles. Veuillez rÃ©essayer plus tard.";
                ViewBag.MainCategories = new List<Categorie>();
                ViewBag.CategorySubcategories = new Dictionary<string, List<Categorie>>();

                return View("Index", new List<Produit>());
            }
        }

        // GET: Produits/Create (Admin only)
        public IActionResult Create()
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }
            return View();
        }

        // POST: Produits/Create (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Produit produit, string tailles, string couleurs, string images)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            if (ModelState.IsValid)
            {
                if (!string.IsNullOrEmpty(tailles))
                {
                    produit.Tailles = tailles.Split(',').Select(t => t.Trim()).ToList();
                }
                if (!string.IsNullOrEmpty(couleurs))
                {
                    produit.Couleurs = couleurs.Split(',').Select(c => c.Trim()).ToList();
                }
                if (!string.IsNullOrEmpty(images))
                {
                    produit.Images = images.Split(',').Select(i => i.Trim()).ToList();
                }

                await _produitService.CreateAsync(produit);

                await _logService.CreateAsync(new Log
                {
                    UserId = HttpContext.Session.GetString("UserId"),
                    UserName = HttpContext.Session.GetString("UserEmail"),
                    Action = "CrÃ©ation produit",
                    Description = $"Produit crÃ©Ã©: {produit.Nom}",
                    Entite = "Produit",
                    EntiteId = produit.Id
                });

                TempData["Success"] = "Produit crÃ©Ã© avec succÃ¨s!";
                return RedirectToAction("Manage");
            }
            return View(produit);
        }

        // GET: Produits/Edit/5 (Admin only)
        public async Task<IActionResult> Edit(string id)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var produit = await _produitService.GetByIdAsync(id);
            if (produit == null)
            {
                return NotFound();
            }
            return View(produit);
        }

        // POST: Produits/Edit/5 (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, Produit produit, string tailles, string couleurs, string images)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            if (ModelState.IsValid)
            {
                if (!string.IsNullOrEmpty(tailles))
                {
                    produit.Tailles = tailles.Split(',').Select(t => t.Trim()).ToList();
                }
                if (!string.IsNullOrEmpty(couleurs))
                {
                    produit.Couleurs = couleurs.Split(',').Select(c => c.Trim()).ToList();
                }
                if (!string.IsNullOrEmpty(images))
                {
                    produit.Images = images.Split(',').Select(i => i.Trim()).ToList();
                }

                await _produitService.UpdateAsync(id, produit);

                await _logService.CreateAsync(new Log
                {
                    UserId = HttpContext.Session.GetString("UserId"),
                    UserName = HttpContext.Session.GetString("UserEmail"),
                    Action = "Modification produit",
                    Description = $"Produit modifiÃ©: {produit.Nom}",
                    Entite = "Produit",
                    EntiteId = id
                });

                TempData["Success"] = "Produit modifiÃ© avec succÃ¨s!";
                return RedirectToAction("Manage");
            }
            return View(produit);
        }

        // GET: Produits/Delete/5 (Admin only)
        public async Task<IActionResult> Delete(string id)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var produit = await _produitService.GetByIdAsync(id);
            if (produit == null)
            {
                return NotFound();
            }
            return View(produit);
        }

        // POST: Produits/Delete/5 (Admin only)
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var produit = await _produitService.GetByIdAsync(id);
            if (produit != null)
            {
                await _produitService.DeleteAsync(id);

                await _logService.CreateAsync(new Log
                {
                    UserId = HttpContext.Session.GetString("UserId"),
                    UserName = HttpContext.Session.GetString("UserEmail"),
                    Action = "Suppression produit",
                    Description = $"Produit supprimÃ©: {produit.Nom}",
                    Entite = "Produit",
                    EntiteId = id
                });
            }

            TempData["Success"] = "Produit supprimÃ© avec succÃ¨s!";
            return RedirectToAction("Manage");
        }

        // GET: Produits/Manage (Admin only)
        public async Task<IActionResult> Manage()
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var produits = await _produitService.GetAllAsync();
            return View(produits);
        }

        private static string MaskConnectionString(string? connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                return "(empty)";
            }

            const string separator = "://";
            var separatorIndex = connectionString.IndexOf(separator, StringComparison.Ordinal);
            var atIndex = connectionString.IndexOf('@');

            if (separatorIndex >= 0 && atIndex > separatorIndex)
            {
                var credentialsStart = separatorIndex + separator.Length;
                var credentialsLength = atIndex - credentialsStart;
                var credentials = connectionString.Substring(credentialsStart, credentialsLength);
                var colonIndex = credentials.IndexOf(':');

                var maskedCredentials = colonIndex >= 0
                    ? credentials.Substring(0, colonIndex + 1) + "***"
                    : "***";

                return connectionString.Substring(0, credentialsStart)
                    + maskedCredentials
                    + connectionString.Substring(atIndex);
            }

            return connectionString;
        }

        private async Task PopulateWishlistStateAsync()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrWhiteSpace(userId))
            {
                ViewBag.WishlistProductIds = Array.Empty<string>();
                return;
            }

            var wishlist = await _wishlistService.GetWishlistByUserId(userId);
            ViewBag.WishlistProductIds = wishlist?.Items
                .Where(item => !string.IsNullOrWhiteSpace(item.ProductId))
                .Select(item => item.ProductId)
                .Distinct(StringComparer.Ordinal)
                .ToArray()
                ?? Array.Empty<string>();
        }
    }
}
