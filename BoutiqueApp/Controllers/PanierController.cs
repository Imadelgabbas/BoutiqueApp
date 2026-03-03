using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;

namespace BoutiqueApp.Controllers
{
    public class PanierController : Controller
    {
        private readonly IPanierService _panierService;
        private readonly IProduitService _produitService;

        public PanierController(IPanierService panierService, IProduitService produitService)
        {
            _panierService = panierService;
            _produitService = produitService;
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
            return View(panier);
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
            if (produit == null)
            {
                return NotFound();
            }

            var item = new PanierItem
            {
                ProduitId = produitId,
                NomProduit = produit.Nom,
                Prix = produit.PrixPromo ?? produit.Prix,
                Quantite = quantite > 0 ? quantite : 1,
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
        public async Task<IActionResult> UpdateQuantity(string produitId, int quantite)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            await _panierService.UpdateItemQuantityAsync(userId, produitId, quantite);
            return RedirectToAction("Index");
        }

        // POST: Panier/Remove
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(string produitId)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            await _panierService.RemoveItemAsync(userId, produitId);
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

            return View(panier);
        }
    }
}
