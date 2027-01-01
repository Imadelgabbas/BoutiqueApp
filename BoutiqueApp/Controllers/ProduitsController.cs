using System.Globalization;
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
        private readonly IImageUploadService _imageUploadService;
        private readonly ILogService _logService;
        private readonly IWishlistService _wishlistService;
        private readonly ILogger<ProduitsController> _logger;
        private readonly MongoDbSettings _mongoSettings;

        public ProduitsController(
            IProduitService produitService,
            ICategorieService categorieService,
            IImageUploadService imageUploadService,
            ILogService logService,
            IWishlistService wishlistService,
            ILogger<ProduitsController> logger,
            IOptions<MongoDbSettings> mongoOptions)
        {
            _produitService = produitService;
            _categorieService = categorieService;
            _imageUploadService = imageUploadService;
            _logService = logService;
            _wishlistService = wishlistService;
            _logger = logger;
            _mongoSettings = mongoOptions.Value;
        }

        // GET: Produits
        public async Task<IActionResult> Index(string? categorie, string? search, string? pointure = null, string? sousCategorie = null)
        {
            try
            {
                var (mainCategories, subcategories) = await LoadCatalogNavigationAsync();
                categorie = categorie?.Trim();
                List<Produit>? categoryProducts = null;

                if (!string.IsNullOrEmpty(categorie))
                {
                    var mainCategory = mainCategories.Find(item =>
                        string.Equals(item.Nom, categorie, StringComparison.OrdinalIgnoreCase));
                    categorie = mainCategory?.Nom
                        ?? subcategories.Values.SelectMany(items => items).FirstOrDefault(item =>
                            string.Equals(item.Nom, categorie, StringComparison.OrdinalIgnoreCase))?.Nom
                        ?? categorie;
                    ViewBag.Categorie = categorie;

                    categoryProducts = await _produitService.GetByCategorieAsync(categorie);
                    if (mainCategory is null && categoryProducts.Count == 0)
                    {
                        categoryProducts = await _produitService.GetBySousCategorieAsync(categorie);
                    }

                    var selectedSubcategory = sousCategorie?.Trim();
                    if (!string.IsNullOrEmpty(selectedSubcategory))
                    {
                        categoryProducts = categoryProducts.Where(product => string.Equals(
                            product.SousCategorie?.Trim(), selectedSubcategory, StringComparison.OrdinalIgnoreCase)).ToList();
                        ViewBag.SousCategorie = selectedSubcategory;
                    }
                }

                List<Produit> produits;
                if (!string.IsNullOrEmpty(search))
                {
                    produits = await _produitService.SearchAsync(search);
                    ViewBag.Search = search;
                    if (categoryProducts is not null)
                    {
                        var categoryProductIds = categoryProducts.Select(product => product.Id).ToHashSet();
                        produits = produits.Where(product => categoryProductIds.Contains(product.Id)).ToList();
                    }
                }
                else
                {
                    produits = categoryProducts ?? await _produitService.GetAllAsync();
                }

                produits = produits.Where(product => product.Actif).ToList();
                if (categoryProducts is not null)
                {
                    produits = ApplyShoeSizeFilter(produits, pointure);
                }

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

                TempData["Error"] = "Le catalogue est temporairement indisponible. Veuillez réessayer plus tard.";
                ViewBag.Categorie = categorie;
                ViewBag.Search = search;
                ViewBag.MainCategories = new List<Categorie>();
                ViewBag.CategorySubcategories = new Dictionary<string, List<Categorie>>();
                ViewBag.WishlistProductIds = Array.Empty<string>();

                return View(new List<Produit>());
            }
        }

        private async Task<(List<Categorie> Main, Dictionary<string, List<Categorie>> Subcategories)> LoadCatalogNavigationAsync()
        {
            var mainCategories = await _categorieService.GetMainCategoriesAsync();
            var subcategories = new Dictionary<string, List<Categorie>>();
            foreach (var category in mainCategories)
            {
                var categoryId = category.Id ?? string.Empty;
                subcategories[categoryId] = await _categorieService.GetSubCategoriesAsync(categoryId);
            }

            ViewBag.MainCategories = mainCategories;
            ViewBag.CategorySubcategories = subcategories;
            return (mainCategories, subcategories);
        }

        private List<Produit> ApplyShoeSizeFilter(List<Produit> products, string? pointure)
        {
            var productsWithShoeSizes = products.Select(product => new
            {
                Product = product,
                Sizes = product.GetEffectiveVariants()
                    .Where(variant => variant.Quantite > 0)
                    .Select(variant => ParseShoeSize(variant.Taille))
                    .OfType<decimal>()
                    .ToHashSet()
            }).ToList();

            ViewBag.ShoeSizes = productsWithShoeSizes.SelectMany(item => item.Sizes)
                .Distinct()
                .Order()
                .ToArray();

            var selectedLabel = pointure?.Trim();
            if (string.IsNullOrEmpty(selectedLabel))
            {
                return products;
            }

            var size = ParseShoeSize(selectedLabel);
            ViewBag.Pointure = size?.ToString("G29", CultureInfo.InvariantCulture) ?? selectedLabel;
            return productsWithShoeSizes
                .Where(item => size.HasValue && item.Sizes.Contains(size.Value))
                .Select(item => item.Product)
                .ToList();
        }

        private static decimal? ParseShoeSize(string value)
        {
            return decimal.TryParse(
                value.Replace(',', '.'),
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var size) && size > 0 ? size : null;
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
                
                await LoadCatalogNavigationAsync();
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

                TempData["Error"] = "Les promotions sont temporairement indisponibles. Veuillez réessayer plus tard.";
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
        public async Task<IActionResult> Create(
            Produit produit,
            string? variantesData,
            string? tailles,
            string? couleurs,
            string? images,
            string? manualImagesData,
            string? uploadedImagesData,
            List<IFormFile>? imageFiles,
            string stockParTailleData = "",
            CancellationToken cancellationToken = default)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            TryApplyVariantData(produit, variantesData, tailles, couleurs, stockParTailleData);
            await TryApplyProductImagesAsync(
                produit,
                images,
                manualImagesData,
                uploadedImagesData,
                imageFiles,
                cancellationToken);

            if (ModelState.IsValid)
            {
                await _produitService.CreateAsync(produit);

                await _logService.CreateAsync(new Log
                {
                    UserId = HttpContext.Session.GetString("UserId"),
                    UserName = HttpContext.Session.GetString("UserEmail"),
                    Action = "Création produit",
                    Description = $"Produit créé: {produit.Nom}",
                    Entite = "Produit",
                    EntiteId = produit.Id
                });

                TempData["Success"] = "Produit créé avec succès!";
                return RedirectToAction("Manage");
            }

            PrepareProductFormViewData(variantesData, manualImagesData, produit);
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

            produit.EnsureVariantsInitializedFromLegacy();
            return View(produit);
        }

        // POST: Produits/Edit/5 (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            string id,
            Produit produit,
            string? variantesData,
            string? tailles,
            string? couleurs,
            string? images,
            string? manualImagesData,
            string? uploadedImagesData,
            List<IFormFile>? imageFiles,
            string stockParTailleData = "",
            CancellationToken cancellationToken = default)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            TryApplyVariantData(produit, variantesData, tailles, couleurs, stockParTailleData);
            await TryApplyProductImagesAsync(
                produit,
                images,
                manualImagesData,
                uploadedImagesData,
                imageFiles,
                cancellationToken);

            if (ModelState.IsValid)
            {
                await _produitService.UpdateAsync(id, produit);

                await _logService.CreateAsync(new Log
                {
                    UserId = HttpContext.Session.GetString("UserId"),
                    UserName = HttpContext.Session.GetString("UserEmail"),
                    Action = "Modification produit",
                    Description = $"Produit modifié: {produit.Nom}",
                    Entite = "Produit",
                    EntiteId = id
                });

                TempData["Success"] = "Produit modifié avec succès!";
                return RedirectToAction("Manage");
            }

            PrepareProductFormViewData(variantesData, manualImagesData, produit);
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
                    Description = $"Produit supprimé: {produit.Nom}",
                    Entite = "Produit",
                    EntiteId = id
                });
            }

            TempData["Success"] = "Produit supprimé avec succès !";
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

        private void PrepareProductFormViewData(string? variantesData, string? manualImagesData, Produit? produit = null)
        {
            if (!string.IsNullOrWhiteSpace(variantesData))
            {
                ViewData["SubmittedVariantesData"] = variantesData;
            }
            else if (HasMeaningfulVariants(produit?.Variantes))
            {
                ViewData["SubmittedVariantesData"] = System.Text.Json.JsonSerializer.Serialize(
                    produit!.Variantes.Select(variant => new
                    {
                        couleur = variant.Couleur,
                        taille = variant.Taille,
                        quantite = variant.Quantite
                    }));
            }
            else
            {
                ViewData["SubmittedVariantesData"] = string.Empty;
            }

            if (!string.IsNullOrWhiteSpace(manualImagesData))
            {
                ViewData["SubmittedManualImagesData"] = manualImagesData;
                return;
            }

            if (produit == null)
            {
                ViewData["SubmittedManualImagesData"] = string.Empty;
                return;
            }

            var effectiveImages = produit.GetEffectiveProductImages();
            ViewData["SubmittedManualImagesData"] = effectiveImages.Count > 0
                ? System.Text.Json.JsonSerializer.Serialize(effectiveImages.Select(image => new
                {
                    url = image.Url,
                    couleur = image.Couleur,
                    ordre = image.Ordre
                }))
                : string.Empty;
        }

        private async Task<bool> TryApplyProductImagesAsync(
            Produit produit,
            string? legacyImages,
            string? manualImagesData,
            string? uploadedImagesData,
            IReadOnlyList<IFormFile>? imageFiles,
            CancellationToken cancellationToken)
        {
            var hasErrors = false;
            var normalizedImages = new List<ProductImage>();
            var seenImages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            List<ProductImageInput> submittedManualImages;
            try
            {
                submittedManualImages = ParseSubmittedProductImages(
                    HasMeaningfulProductImages(produit.ProductImages) ? produit.ProductImages : null,
                    manualImagesData,
                    legacyImages);
            }
            catch (System.Text.Json.JsonException)
            {
                ModelState.AddModelError(string.Empty, "Les images manuelles sont invalides.");
                produit.ProductImages = new List<ProductImage>();
                produit.NormalizeImageData();
                return false;
            }

            for (var index = 0; index < submittedManualImages.Count; index++)
            {
                var row = submittedManualImages[index];
                var normalizedUrl = NormalizeImageReference(row.Url);
                var normalizedColor = NormalizeVariantValue(row.Couleur);
                var normalizedOrder = Math.Max(0, row.Ordre);
                var hasContent = !string.IsNullOrWhiteSpace(normalizedUrl)
                    || !string.IsNullOrWhiteSpace(normalizedColor)
                    || row.Ordre > 0;

                if (!hasContent)
                {
                    continue;
                }

                if (row.Ordre < 0)
                {
                    ModelState.AddModelError(string.Empty, $"L'ordre d'affichage de l'image manuelle ligne {index + 1} est invalide.");
                    hasErrors = true;
                    continue;
                }

                if (string.IsNullOrWhiteSpace(normalizedUrl))
                {
                    ModelState.AddModelError(string.Empty, $"L'URL de l'image manuelle ligne {index + 1} est obligatoire.");
                    hasErrors = true;
                    continue;
                }

                var imageKey = $"{normalizedUrl}::{normalizedColor}";
                if (!seenImages.Add(imageKey))
                {
                    ModelState.AddModelError(string.Empty, $"L'image {normalizedUrl} est dupliquee pour la meme couleur.");
                    hasErrors = true;
                    continue;
                }

                normalizedImages.Add(new ProductImage
                {
                    Url = normalizedUrl,
                    Couleur = normalizedColor,
                    Ordre = normalizedOrder
                });
            }

            if (!ModelState.IsValid)
            {
                produit.ProductImages = normalizedImages;
                produit.NormalizeImageData();
                return false;
            }

            if (imageFiles != null && imageFiles.Count > 0)
            {
                List<UploadedProductImageInput> uploadedImageRows;
                try
                {
                    uploadedImageRows = ParseSubmittedUploadedProductImages(uploadedImagesData, imageFiles.Count, normalizedImages.Count);
                }
                catch (System.Text.Json.JsonException)
                {
                    ModelState.AddModelError(string.Empty, "Les metadonnees des images a uploader sont invalides.");
                    produit.ProductImages = normalizedImages;
                    produit.NormalizeImageData();
                    return false;
                }

                var usedIndexes = new HashSet<int>();
                foreach (var row in uploadedImageRows.OrderBy(item => item.Ordre).ThenBy(item => item.FileIndex))
                {
                    if (row.FileIndex < 0 || row.FileIndex >= imageFiles.Count)
                    {
                        ModelState.AddModelError(string.Empty, "Une image a uploader n'a pas pu etre associee correctement.");
                        hasErrors = true;
                        continue;
                    }

                    if (!usedIndexes.Add(row.FileIndex))
                    {
                        ModelState.AddModelError(string.Empty, "Une image a uploader est referencee plusieurs fois.");
                        hasErrors = true;
                        continue;
                    }

                    if (row.Ordre < 0)
                    {
                        ModelState.AddModelError(string.Empty, "L'ordre d'affichage d'une image a uploader est invalide.");
                        hasErrors = true;
                        continue;
                    }

                    try
                    {
                        var uploadedUrl = await _imageUploadService.UploadProductImageAsync(imageFiles[row.FileIndex], cancellationToken);
                        normalizedImages.Add(new ProductImage
                        {
                            Url = NormalizeImageReference(uploadedUrl),
                            Couleur = NormalizeVariantValue(row.Couleur),
                            Ordre = Math.Max(0, row.Ordre)
                        });
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Cloudinary upload failed while saving product {ProductName}", produit.Nom);
                        ModelState.AddModelError(string.Empty, $"Impossible d'envoyer l'image '{imageFiles[row.FileIndex].FileName}' vers Cloudinary: {ex.Message}");
                        hasErrors = true;
                    }
                }
            }

            produit.ProductImages = normalizedImages;
            produit.NormalizeImageData();
            return !hasErrors;
        }

        private bool TryApplyVariantData(
            Produit produit,
            string? variantesData,
            string? tailles,
            string? couleurs,
            string? stockParTailleData)
        {
            if (HasMeaningfulVariants(produit.Variantes))
            {
                return TryApplySubmittedVariants(produit, produit.Variantes);
            }

            if (!string.IsNullOrWhiteSpace(variantesData))
            {
                return TryApplySubmittedVariants(produit, variantesData);
            }

            produit.Couleurs = ParseCommaSeparatedValues(couleurs);
            return TryApplySizeStockData(produit, tailles, stockParTailleData);
        }

        private bool TryApplySubmittedVariants(Produit produit, string variantesData)
        {
            List<ProductVariantInput>? submittedVariants;

            try
            {
                submittedVariants = System.Text.Json.JsonSerializer.Deserialize<List<ProductVariantInput>>(variantesData);
            }
            catch (System.Text.Json.JsonException)
            {
                ModelState.AddModelError(string.Empty, "Les variantes produit sont invalides.");
                produit.Variantes = new List<ProductVariant>();
                produit.Stock = 0;
                return false;
            }

            return TryApplySubmittedVariants(produit, submittedVariants?
                .Select(variant => new ProductVariant
                {
                    Couleur = variant.Couleur ?? string.Empty,
                    Taille = variant.Taille ?? string.Empty,
                    Quantite = variant.Quantite
                }));
        }

        private bool TryApplySubmittedVariants(Produit produit, IEnumerable<ProductVariant>? submittedVariants)
        {
            var rows = (submittedVariants ?? Enumerable.Empty<ProductVariant>())
                .Select(variant => new ProductVariantInput
                {
                    Couleur = variant.Couleur,
                    Taille = variant.Taille,
                    Quantite = variant.Quantite
                })
                .ToList();
            var hasMeaningfulRow = rows.Any(row =>
                !string.IsNullOrWhiteSpace(row.Couleur)
                || !string.IsNullOrWhiteSpace(row.Taille)
                || row.Quantite > 0);

            if (!hasMeaningfulRow)
            {
                produit.Variantes = new List<ProductVariant>();
                produit.Couleurs = new List<string>();
                produit.Tailles = new List<string>();
                produit.StockParTaille = new Dictionary<string, int>();
                produit.Stock = 0;
                return true;
            }

            var normalizedVariants = new List<ProductVariant>();
            var seenVariantKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var hasErrors = false;

            for (var index = 0; index < rows.Count; index++)
            {
                var row = rows[index];
                var couleur = NormalizeVariantValue(row.Couleur);
                var taille = NormalizeSizeValue(row.Taille);
                var quantite = Math.Max(0, row.Quantite);

                if (row.Quantite < 0)
                {
                    ModelState.AddModelError(string.Empty, $"La quantité de la variante ligne {index + 1} est invalide.");
                    hasErrors = true;
                    continue;
                }

                if (string.IsNullOrWhiteSpace(couleur))
                {
                    ModelState.AddModelError(string.Empty, $"La couleur est obligatoire pour la variante ligne {index + 1}.");
                    hasErrors = true;
                    continue;
                }

                if (string.IsNullOrWhiteSpace(taille))
                {
                    ModelState.AddModelError(string.Empty, $"La taille est obligatoire pour la variante ligne {index + 1}.");
                    hasErrors = true;
                    continue;
                }

                var variantKey = $"{couleur}::{taille}";
                if (!seenVariantKeys.Add(variantKey))
                {
                    ModelState.AddModelError(string.Empty, $"La variante {couleur} / {taille} est saisie plusieurs fois.");
                    hasErrors = true;
                    continue;
                }

                normalizedVariants.Add(new ProductVariant
                {
                    Couleur = couleur,
                    Taille = taille,
                    Quantite = quantite
                });
            }

            produit.Variantes = normalizedVariants;
            produit.NormalizeInventoryData();
            produit.Stock = produit.Variantes.Sum(variant => Math.Max(0, variant.Quantite));
            return !hasErrors;
        }

        private static bool HasMeaningfulVariants(IEnumerable<ProductVariant>? variants)
        {
            return (variants ?? Enumerable.Empty<ProductVariant>()).Any(variant =>
                !string.IsNullOrWhiteSpace(variant?.Couleur)
                || !string.IsNullOrWhiteSpace(variant?.Taille)
                || (variant?.Quantite ?? 0) > 0);
        }

        private static bool HasMeaningfulProductImages(IEnumerable<ProductImage>? productImages)
        {
            return (productImages ?? Enumerable.Empty<ProductImage>()).Any(image =>
                !string.IsNullOrWhiteSpace(image?.Url)
                || !string.IsNullOrWhiteSpace(image?.Couleur)
                || (image?.Ordre ?? 0) > 0);
        }

        private bool TryApplySizeStockData(Produit produit, string? tailles, string? stockParTailleData)
        {
            var rawTailles = (tailles ?? string.Empty)
                .Split(',', StringSplitOptions.None)
                .Select(NormalizeSizeValue)
                .ToList();
            var rawStocks = (stockParTailleData ?? string.Empty)
                .Split(',', StringSplitOptions.None)
                .Select(value => value.Trim())
                .ToList();

            var rowCount = Math.Max(rawTailles.Count, rawStocks.Count);
            if (rowCount == 0)
            {
                produit.Tailles = new List<string>();
                produit.StockParTaille = new Dictionary<string, int>();
                produit.Variantes = new List<ProductVariant>();
                produit.Stock = 0;
                return true;
            }

            var rows = new List<(string Taille, string StockToken)>(rowCount);
            var hasMeaningfulRow = false;

            for (var index = 0; index < rowCount; index++)
            {
                var taille = index < rawTailles.Count ? rawTailles[index] : string.Empty;
                var stockToken = index < rawStocks.Count ? rawStocks[index] : string.Empty;

                if (!string.IsNullOrWhiteSpace(taille) || !string.IsNullOrWhiteSpace(stockToken))
                {
                    hasMeaningfulRow = true;
                }

                rows.Add((taille, stockToken));
            }

            if (!hasMeaningfulRow)
            {
                produit.Tailles = new List<string>();
                produit.StockParTaille = new Dictionary<string, int>();
                produit.Variantes = new List<ProductVariant>();
                produit.Stock = 0;
                return true;
            }

            var taillesValides = new List<string>();
            var stockParTaille = new Dictionary<string, int>();
            var taillesVues = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var hasErrors = false;

            for (var index = 0; index < rows.Count; index++)
            {
                var (taille, stockToken) = rows[index];
                var quantite = 0;

                if (!string.IsNullOrWhiteSpace(stockToken)
                    && (!int.TryParse(stockToken, out quantite) || quantite < 0))
                {
                    ModelState.AddModelError(string.Empty, $"La quantité de stock pour la ligne {index + 1} est invalide.");
                    hasErrors = true;
                    continue;
                }

                quantite = Math.Max(0, quantite);

                if (string.IsNullOrWhiteSpace(taille))
                {
                    ModelState.AddModelError(string.Empty, "Chaque ligne de stock doit contenir une taille.");
                    hasErrors = true;
                    continue;
                }

                if (!taillesVues.Add(taille))
                {
                    ModelState.AddModelError(string.Empty, $"La taille '{taille}' est saisie plusieurs fois.");
                    hasErrors = true;
                    continue;
                }

                taillesValides.Add(taille);
                stockParTaille[taille] = quantite;
            }

            produit.Tailles = taillesValides;
            produit.StockParTaille = stockParTaille;
            produit.Stock = stockParTaille.Values.Sum();
            produit.EnsureVariantsInitializedFromLegacy();

            return !hasErrors;
        }

        private static List<string> ParseCommaSeparatedValues(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return new List<string>();
            }

            return value
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(item => item.Trim())
                .Where(item => !string.IsNullOrWhiteSpace(item))
                .ToList();
        }

        private static List<ProductImageInput> ParseSubmittedProductImages(
            IEnumerable<ProductImage>? submittedProductImages,
            string? manualImagesData,
            string? legacyImages)
        {
            if (HasMeaningfulProductImages(submittedProductImages))
            {
                return submittedProductImages!
                    .Select(image => new ProductImageInput
                    {
                        Url = image.Url,
                        Couleur = image.Couleur,
                        Ordre = image.Ordre
                    })
                    .ToList();
            }

            if (!string.IsNullOrWhiteSpace(manualImagesData))
            {
                return System.Text.Json.JsonSerializer.Deserialize<List<ProductImageInput>>(manualImagesData)
                    ?? new List<ProductImageInput>();
            }

            return ImageUrlParser.Parse(legacyImages)
                .Select((url, index) => new ProductImageInput
                {
                    Url = url,
                    Couleur = string.Empty,
                    Ordre = index
                })
                .ToList();
        }

        private static List<UploadedProductImageInput> ParseSubmittedUploadedProductImages(
            string? uploadedImagesData,
            int uploadedFileCount,
            int existingImageCount)
        {
            if (!string.IsNullOrWhiteSpace(uploadedImagesData))
            {
                return System.Text.Json.JsonSerializer.Deserialize<List<UploadedProductImageInput>>(uploadedImagesData)
                    ?? new List<UploadedProductImageInput>();
            }

            return Enumerable.Range(0, uploadedFileCount)
                .Select(index => new UploadedProductImageInput
                {
                    FileIndex = index,
                    Couleur = string.Empty,
                    Ordre = existingImageCount + index
                })
                .ToList();
        }

        private static string NormalizeSizeValue(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            return string.Join(" ", value.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim();
        }

        private static string NormalizeVariantValue(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            return string.Join(" ", value.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim();
        }

        private static string NormalizeImageReference(string? value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? string.Empty
                : value.Trim();
        }

        private sealed class ProductVariantInput
        {
            public string? Couleur { get; set; }

            public string? Taille { get; set; }

            public int Quantite { get; set; }
        }

        private sealed class ProductImageInput
        {
            public string? Url { get; set; }

            public string? Couleur { get; set; }

            public int Ordre { get; set; }
        }

        private sealed class UploadedProductImageInput
        {
            public int FileIndex { get; set; }

            public string? Couleur { get; set; }

            public int Ordre { get; set; }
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
