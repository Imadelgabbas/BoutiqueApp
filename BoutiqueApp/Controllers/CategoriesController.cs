using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;

namespace BoutiqueApp.Controllers
{
    public class CategoriesController : Controller
    {
        private readonly ICategorieService _categorieService;
        private readonly ILogService _logService;

        public CategoriesController(ICategorieService categorieService, ILogService logService)
        {
            _categorieService = categorieService;
            _logService = logService;
        }

        // GET: Categories (Admin only)
        public async Task<IActionResult> Index()
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var categories = await _categorieService.GetAllAsync();
            return View(categories);
        }

        // GET: Categories/Create (Admin only)
        public IActionResult Create()
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }
            
            // Get main categories for parent selection
            ViewBag.MainCategories = _categorieService.GetMainCategoriesAsync().Result;
            return View();
        }

        // POST: Categories/Create (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Categorie categorie)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            if (ModelState.IsValid)
            {
                await _categorieService.CreateAsync(categorie);

                await _logService.CreateAsync(new Log
                {
                    UserId = HttpContext.Session.GetString("UserId"),
                    UserName = HttpContext.Session.GetString("UserEmail"),
                    Action = "Création catégorie",
                    Description = $"Catégorie créée: {categorie.Nom}",
                    Entite = "Categorie",
                    EntiteId = categorie.Id
                });

                TempData["Success"] = $"Catégorie '{categorie.Nom}' créée avec succès!";
                return RedirectToAction("Index");
            }

            ViewBag.MainCategories = await _categorieService.GetMainCategoriesAsync();
            return View(categorie);
        }

        // GET: Categories/Edit/5 (Admin only)
        public async Task<IActionResult> Edit(string id)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var categorie = await _categorieService.GetByIdAsync(id);
            if (categorie == null)
            {
                return NotFound();
            }

            ViewBag.MainCategories = await _categorieService.GetMainCategoriesAsync();
            return View(categorie);
        }

        // POST: Categories/Edit/5 (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, Categorie categorie)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            if (ModelState.IsValid)
            {
                await _categorieService.UpdateAsync(id, categorie);

                await _logService.CreateAsync(new Log
                {
                    UserId = HttpContext.Session.GetString("UserId"),
                    UserName = HttpContext.Session.GetString("UserEmail"),
                    Action = "Modification catégorie",
                    Description = $"Catégorie modifiée: {categorie.Nom}",
                    Entite = "Categorie",
                    EntiteId = id
                });

                TempData["Success"] = $"Catégorie '{categorie.Nom}' modifiée avec succès!";
                return RedirectToAction("Index");
            }

            ViewBag.MainCategories = await _categorieService.GetMainCategoriesAsync();
            return View(categorie);
        }

        // GET: Categories/Delete/5 (Admin only)
        public async Task<IActionResult> Delete(string id)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var categorie = await _categorieService.GetByIdAsync(id);
            if (categorie == null)
            {
                return NotFound();
            }

            return View(categorie);
        }

        // POST: Categories/Delete/5 (Admin only)
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var categorie = await _categorieService.GetByIdAsync(id);
            if (categorie != null)
            {
                await _categorieService.DeleteAsync(id);

                await _logService.CreateAsync(new Log
                {
                    UserId = HttpContext.Session.GetString("UserId"),
                    UserName = HttpContext.Session.GetString("UserEmail"),
                    Action = "Suppression catégorie",
                    Description = $"Catégorie supprimée: {categorie.Nom}",
                    Entite = "Categorie",
                    EntiteId = id
                });

                TempData["Success"] = $"Catégorie supprimée avec succès!";
            }

            return RedirectToAction("Index");
        }
    }
}
