using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Models;
using BoutiqueApp.Services;
using BoutiqueApp.Services.Interfaces;

namespace BoutiqueApp.Controllers
{
    public class PanierController : Controller
    {
        private readonly IPanierService _panierService;
        private readonly IProduitService _produitService;
        private readonly IUserService _userService;
        private readonly ISettingsService _settingsService;

        public PanierController(
            IPanierService panierService,
            IProduitService produitService,
            IUserService userService,
            ISettingsService settingsService)
        {
            _panierService = panierService;
            _produitService = produitService;
            _userService = userService;
            _settingsService = settingsService;
        }

        // GET: Panier
        public async Task<IActionResult> Index()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            var panier = await _panierService.GetOrCreateAsync(userId);
            var settings = await _settingsService.GetSettingsAsync() ?? new Settings();
            return View(new PanierViewModel
            {
                Panier = panier,
                Pricing = CartPricingCalculator.Calculate(panier, settings)
            });
        }

        // POST: Panier/Add
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(string produitId, int quantite, string? taille, string? couleur)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            var produit = await _produitService.GetByIdAsync(produitId);
            if (produit == null || !produit.Actif)
            {
                return NotFound();
            }

            produit.NormalizeInventoryData();

            var couleursDisponibles = produit.GetAvailableColors();
            var taillesDisponibles = produit.GetAvailableSizes(couleur);

            if (couleursDisponibles.Count > 0)
            {
                if (string.IsNullOrWhiteSpace(couleur))
                {
                    if (couleursDisponibles.Count == 1)
                    {
                        couleur = couleursDisponibles[0];
                        taillesDisponibles = produit.GetAvailableSizes(couleur);
                    }
                    else
                    {
                        TempData["Error"] = "Veuillez choisir une couleur avant d'ajouter ce produit au panier.";
                        return RedirectToAction("Details", "Produits", new { id = produitId });
                    }
                }
                else if (!couleursDisponibles.Contains(couleur.Trim(), StringComparer.OrdinalIgnoreCase))
                {
                    TempData["Error"] = "La couleur sélectionnée n'est pas disponible.";
                    return RedirectToAction("Details", "Produits", new { id = produitId });
                }
            }

            if (taillesDisponibles.Count > 0)
            {
                if (string.IsNullOrWhiteSpace(taille))
                {
                    if (taillesDisponibles.Count == 1)
                    {
                        taille = taillesDisponibles[0];
                    }
                    else
                    {
                        TempData["Error"] = "Veuillez choisir une taille avant d'ajouter ce produit au panier.";
                        return RedirectToAction("Details", "Produits", new { id = produitId });
                    }
                }
                else if (!taillesDisponibles.Contains(taille.Trim(), StringComparer.OrdinalIgnoreCase))
                {
                    TempData["Error"] = "La taille sélectionnée n'est pas disponible pour cette couleur.";
                    return RedirectToAction("Details", "Produits", new { id = produitId });
                }
            }

            couleur = NormalizeCartValue(couleur);
            taille = NormalizeCartValue(taille);
            var quantiteDemandee = quantite > 0 ? quantite : 1;
            var panier = await _panierService.GetOrCreateAsync(userId);
            var quantiteDejaDansPanier = panier.Items
                .Where(item =>
                    item.ProduitId == produitId
                    && string.Equals(NormalizeCartValue(item.Couleur) ?? string.Empty, couleur ?? string.Empty, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(NormalizeCartValue(item.Taille) ?? string.Empty, taille ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                .Sum(item => item.Quantite);
            var quantiteTotaleDemandee = quantiteDemandee + quantiteDejaDansPanier;
            var stockDisponible = produit.GetStockForVariant(couleur, taille);

            if (quantiteTotaleDemandee > stockDisponible)
            {
                var variantLabel = BuildVariantLabel(couleur, taille);
                TempData["Error"] = quantiteDejaDansPanier > 0
                    ? $"Stock insuffisant pour {variantLabel}. Stock disponible: {stockDisponible}. Deja dans le panier: {quantiteDejaDansPanier}. Quantite demandee en plus: {quantiteDemandee}. Total demande: {quantiteTotaleDemandee}."
                    : $"Stock insuffisant pour {variantLabel}. Stock disponible: {stockDisponible}. Quantite demandee: {quantiteDemandee}.";
                return RedirectToAction("Details", "Produits", new { id = produitId });
            }

            var item = new PanierItem
            {
                ProduitId = produitId,
                NomProduit = produit.Nom,
                Prix = produit.PrixPromo ?? produit.Prix,
                Quantite = quantiteDemandee,
                Taille = taille,
                Couleur = couleur,
                Image = produit.Images.FirstOrDefault()
            };

            await _panierService.AddItemAsync(userId, item);

            TempData["Success"] = "Produit ajouté au panier!";
            return RedirectToAction("Index");
        }

        // POST: Panier/UpdateQuantity
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateQuantity(string produitId, int quantite, string? taille, string? couleur)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            couleur = NormalizeCartValue(couleur);
            taille = NormalizeCartValue(taille);

            if (quantite > 0)
            {
                var produit = await _produitService.GetByIdAsync(produitId);
                if (produit == null || !produit.Actif)
                {
                    TempData["Error"] = "Ce produit n'est plus disponible.";
                    return RedirectToAction("Index");
                }

                produit.NormalizeInventoryData();
                var stockDisponible = produit.GetStockForVariant(couleur, taille);
                if (quantite > stockDisponible)
                {
                    TempData["Error"] = $"Stock insuffisant pour {produit.Nom} ({BuildVariantLabel(couleur, taille)}). Stock disponible: {stockDisponible}. Quantite demandee: {quantite}.";
                    return RedirectToAction("Index");
                }
            }

            await _panierService.UpdateItemQuantityAsync(userId, produitId, quantite, taille, couleur);
            return RedirectToAction("Index");
        }

        // POST: Panier/Remove
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(string produitId, string? taille, string? couleur)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            await _panierService.RemoveItemAsync(userId, produitId, taille, couleur);
            TempData["Success"] = "Produit retiré du panier!";
            return RedirectToAction("Index");
        }

        // POST: Panier/Clear
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Clear()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            await _panierService.ClearAsync(userId);
            TempData["Success"] = "Panier vidé!";
            return RedirectToAction("Index");
        }

        // GET: Panier/Checkout
        public async Task<IActionResult> Checkout()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            var panier = await _panierService.GetByUserIdAsync(userId);
            if (panier == null || !panier.Items.Any())
            {
                TempData["Error"] = "Votre panier est vide!";
                return RedirectToAction("Index");
            }

            var checkoutViewModel = await BuildCheckoutViewModelAsync(userId, panier);
            return View(checkoutViewModel);
        }

        internal async Task<CheckoutViewModel> BuildCheckoutViewModelAsync(
            string userId,
            Panier panier,
            CheckoutViewModel? existingModel = null)
        {
            var settings = await _settingsService.GetSettingsAsync() ?? new Settings();
            var user = await _userService.GetByIdAsync(userId);
            var model = existingModel ?? new CheckoutViewModel();

            var pricing = CartPricingCalculator.Calculate(panier, settings);
            model.Panier = panier;
            model.Pricing = pricing;

            if (string.IsNullOrWhiteSpace(model.Telephone) && !string.IsNullOrWhiteSpace(user?.Telephone))
            {
                model.Telephone = user.Telephone.Trim();
            }

            return model;
        }

        private static string BuildVariantLabel(string? couleur, string? taille)
        {
            var variantParts = new List<string>();

            if (!string.IsNullOrWhiteSpace(couleur))
            {
                variantParts.Add($"la couleur {couleur.Trim()}");
            }

            if (!string.IsNullOrWhiteSpace(taille))
            {
                variantParts.Add($"la taille {taille.Trim()}");
            }

            return variantParts.Count > 0
                ? string.Join(" / ", variantParts)
                : "ce produit";
        }

        private static string? NormalizeCartValue(string? value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? null
                : string.Join(" ", value.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim();
        }
    }
}
