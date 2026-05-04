using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace BoutiqueApp.Controllers
{
    public class WishlistController : Controller
    {
        private const string GuestMessage = "Connectez-vous pour ajouter a la wishlist.";
        private const string DefaultProductImage = "/images/default-shoe.jpg";

        private readonly IWishlistService _wishlistService;

        public WishlistController(IWishlistService wishlistService)
        {
            _wishlistService = wishlistService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? format = null)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrWhiteSpace(userId))
            {
                return BuildGuestResponse(format);
            }

            var items = await BuildWishlistItemsAsync(userId);
            var viewModel = new WishlistPageViewModel
            {
                Items = items
            };

            if (WantsJson(format))
            {
                return Json(new
                {
                    success = true,
                    count = viewModel.Count,
                    items = viewModel.Items
                });
            }

            return View(viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Toggle(string productId)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrWhiteSpace(userId))
            {
                return BuildGuestResponse();
            }

            productId = (productId ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(productId))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Produit introuvable."
                });
            }

            var isAlreadyInWishlist = await _wishlistService.IsInWishlist(userId, productId);
            bool operationSucceeded;

            if (isAlreadyInWishlist)
            {
                operationSucceeded = await _wishlistService.RemoveProduct(userId, productId);
            }
            else
            {
                operationSucceeded = await _wishlistService.AddProduct(userId, productId);
            }

            if (!operationSucceeded && !isAlreadyInWishlist)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Ce produit n'est plus disponible dans la wishlist."
                });
            }

            var items = await BuildWishlistItemsAsync(userId);
            var isInWishlist = operationSucceeded ? !isAlreadyInWishlist : await _wishlistService.IsInWishlist(userId, productId);

            return Json(new
            {
                success = true,
                isInWishlist,
                count = items.Count,
                items,
                message = isInWishlist ? "Produit ajoute a la wishlist." : "Produit retire de la wishlist."
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(string productId)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrWhiteSpace(userId))
            {
                return BuildGuestResponse();
            }

            productId = (productId ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(productId))
            {
                await _wishlistService.RemoveProduct(userId, productId);
            }

            var items = await BuildWishlistItemsAsync(userId);

            if (WantsJson())
            {
                return Json(new
                {
                    success = true,
                    count = items.Count,
                    items,
                    message = "Produit retire de la wishlist."
                });
            }

            TempData["Success"] = "Produit retire de la wishlist.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Count()
        {
            var userId = HttpContext.Session.GetString("UserId");
            var count = string.IsNullOrWhiteSpace(userId)
                ? 0
                : await _wishlistService.Count(userId);

            return Json(new
            {
                count
            });
        }

        private async Task<List<WishlistProductCardViewModel>> BuildWishlistItemsAsync(string userId)
        {
            var products = await _wishlistService.GetWishlistProducts(userId);
            return products.Select(BuildWishlistItem).ToList();
        }

        private WishlistProductCardViewModel BuildWishlistItem(Produit product)
        {
            var productId = product.Id ?? string.Empty;
            var image = ResolveImage(product);
            var detailsHref = Url.Action("Details", "Produits", new { id = productId }) ?? "/Produits";
            var currentPrice = (product.EnPromotion && product.PrixPromo.HasValue ? product.PrixPromo.Value : product.Prix).ToString("N2") + " DH";
            var originalPrice = product.EnPromotion && product.PrixPromo.HasValue
                ? product.Prix.ToString("N2") + " DH"
                : string.Empty;
            var title = string.IsNullOrWhiteSpace(product.Nom) ? "Produit Maison Cuir" : product.Nom.Trim();

            return new WishlistProductCardViewModel
            {
                Id = productId,
                ProductId = productId,
                Name = title,
                Title = title,
                Brand = string.IsNullOrWhiteSpace(product.Marque) ? string.Empty : product.Marque.Trim(),
                Category = string.IsNullOrWhiteSpace(product.Categorie) ? (product.SousCategorie ?? string.Empty).Trim() : product.Categorie.Trim(),
                Image = image,
                ImageSrc = image,
                ImageAlt = title,
                Price = currentPrice,
                OriginalPrice = originalPrice,
                Url = detailsHref,
                DetailsHref = detailsHref
            };
        }

        private static string ResolveImage(Produit product)
        {
            var image = product.Images?.FirstOrDefault(entry => !string.IsNullOrWhiteSpace(entry));
            return string.IsNullOrWhiteSpace(image) ? DefaultProductImage : image;
        }

        private IActionResult BuildGuestResponse(string? format = null)
        {
            if (WantsJson(format))
            {
                return Unauthorized(new
                {
                    success = false,
                    requiresLogin = true,
                    message = GuestMessage,
                    loginUrl = Url.Action("Login", "Users") ?? "/Users/Login",
                    count = 0,
                    items = Array.Empty<WishlistProductCardViewModel>()
                });
            }

            TempData["Error"] = GuestMessage;
            return RedirectToAction("Login", "Users");
        }

        private bool WantsJson(string? format = null)
        {
            if (string.Equals(format, "json", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (Request.Headers.TryGetValue("X-Requested-With", out var requestedWith)
                && string.Equals(requestedWith.ToString(), "XMLHttpRequest", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var acceptHeaders = Request.Headers.Accept;
            if (acceptHeaders.Count > 0 && acceptHeaders.Any(value => value?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true))
            {
                return true;
            }

            return false;
        }
    }
}
