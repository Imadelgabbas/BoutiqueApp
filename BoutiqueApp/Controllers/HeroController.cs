using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;

namespace BoutiqueApp.Controllers
{
    public class HeroController : Controller
    {
        private readonly IHeroSettingsService _heroSettingsService;

        public HeroController(IHeroSettingsService heroSettingsService)
        {
            _heroSettingsService = heroSettingsService;
        }

        public async Task<IActionResult> Index()
        {
            // Admin only check
            var userRole = HttpContext.Session.GetString("UserRole");
            if (!RolePermissions.CanAccessAdmin(userRole))
            {
                return RedirectToAction("Index", "Home");
            }

            var settings = await _heroSettingsService.GetAsync();
            return View(settings);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update(
            HeroSettings model,
            IFormFile? backgroundImage,
            IFormFile? productImage)
        {
            // Admin only check
            var userRole = HttpContext.Session.GetString("UserRole");
            if (!RolePermissions.CanAccessAdmin(userRole))
            {
                return RedirectToAction("Index", "Home");
            }

            // Handle background image upload
            if (backgroundImage != null && backgroundImage.Length > 0)
            {
                try
                {
                    var fileName = "hero-bg-" + Guid.NewGuid() + Path.GetExtension(backgroundImage.FileName);
                    var directory = Path.Combine("wwwroot/images/hero");
                    Directory.CreateDirectory(directory);
                    
                    var path = Path.Combine(directory, fileName);
                    using var stream = new FileStream(path, FileMode.Create);
                    await backgroundImage.CopyToAsync(stream);
                    model.BackgroundImagePath = "/images/hero/" + fileName;
                }
                catch (Exception ex)
                {
                    TempData["Error"] = $"Erreur lors de l'upload de l'image de fond: {ex.Message}";
                    return RedirectToAction("Index");
                }
            }

            // Handle product image upload
            if (productImage != null && productImage.Length > 0)
            {
                try
                {
                    var fileName = "hero-product-" + Guid.NewGuid() + Path.GetExtension(productImage.FileName);
                    var directory = Path.Combine("wwwroot/images/hero");
                    Directory.CreateDirectory(directory);
                    
                    var path = Path.Combine(directory, fileName);
                    using var stream = new FileStream(path, FileMode.Create);
                    await productImage.CopyToAsync(stream);
                    model.ProductImagePath = "/images/hero/" + fileName;
                }
                catch (Exception ex)
                {
                    TempData["Error"] = $"Erreur lors de l'upload de l'image produit: {ex.Message}";
                    return RedirectToAction("Index");
                }
            }

            model.UpdatedBy = HttpContext.Session.GetString("UserEmail") ?? "Admin";
            await _heroSettingsService.UpdateAsync(model);

            TempData["Success"] = "Paramètres héro mis à jour avec succès !";
            return RedirectToAction("Index");
        }
    }
}
