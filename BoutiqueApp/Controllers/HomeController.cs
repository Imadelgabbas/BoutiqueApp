using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Models;
using BoutiqueApp.Services;
using BoutiqueApp.Services.Interfaces;

namespace BoutiqueApp.Controllers
{
    public class HomeController : Controller
    {
        private readonly ContactMessageService _contactService;
        private readonly IHeroSettingsService _heroSettingsService;

        public HomeController(ContactMessageService contactService, IHeroSettingsService heroSettingsService)
        {
            _contactService = contactService;
            _heroSettingsService = heroSettingsService;
        }

        public async Task<IActionResult> Index()
        {
            var heroSettings = await _heroSettingsService.GetAsync();
            ViewBag.Hero = heroSettings;
            return View();
        }

        public IActionResult About()
        {
            return View();
        }

        public IActionResult Contact()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Contact(string nom, string email, string telephone, string sujet, string message)
        {
            if (string.IsNullOrWhiteSpace(nom) || string.IsNullOrWhiteSpace(email) || 
                string.IsNullOrWhiteSpace(sujet) || string.IsNullOrWhiteSpace(message))
            {
                TempData["Error"] = "Veuillez remplir tous les champs obligatoires.";
                return RedirectToAction("Contact");
            }

            var contactMessage = new ContactMessage
            {
                Nom = nom,
                Email = email,
                Telephone = telephone,
                Sujet = sujet,
                Message = message
            };

            await _contactService.CreateAsync(contactMessage);

            TempData["Success"] = "Votre message a �t� envoy� avec succ�s! Nous vous r�pondrons d�s que possible.";
            return RedirectToAction("Contact");
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
