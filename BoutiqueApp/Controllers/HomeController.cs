using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Models;
using BoutiqueApp.Services;

namespace BoutiqueApp.Controllers
{
    public class HomeController : Controller
    {
        private readonly ContactMessageService _contactService;

        public HomeController(ContactMessageService contactService)
        {
            _contactService = contactService;
        }

        public IActionResult Index()
        {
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

            TempData["Success"] = "Votre message a été envoyé avec succès! Nous vous répondrons dès que possible.";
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
