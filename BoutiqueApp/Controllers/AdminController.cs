using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Models;
using BoutiqueApp.Services;
using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;

namespace BoutiqueApp.Controllers
{
    public class AdminController : Controller
    {
        private readonly ICommandeService _commandeService;
        private readonly IProduitService _produitService;
        private readonly IUserService _userService;
        private readonly IPaiementService _paiementService;
        private readonly ISupportTicketService _ticketService;
        private readonly ISettingsService _settingsService;
        private readonly ContactMessageService _contactService;

        public AdminController(
            ICommandeService commandeService,
            IProduitService produitService,
            IUserService userService,
            IPaiementService paiementService,
            ISupportTicketService ticketService,
            ISettingsService settingsService,
            ContactMessageService contactService)
        {
            _commandeService = commandeService;
            _produitService = produitService;
            _userService = userService;
            _paiementService = paiementService;
            _ticketService = ticketService;
            _settingsService = settingsService;
            _contactService = contactService;
        }

        // GET: Admin (Dashboard)
        public async Task<IActionResult> Index()
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var commandes = await _commandeService.GetAllAsync();
            var produits = await _produitService.GetAllAsync();
            var users = await _userService.GetAllAsync();
            var tickets = await _ticketService.GetAllAsync();
            var messages = await _contactService.GetUnreadAsync();

            var actor = users.FirstOrDefault(u => u.Id == HttpContext.Session.GetString("UserId"))
                ?? new User { Actif = false };
            var dashboard = BoutiqueApp.ViewModels.AdminDashboardViewModel.Create(
                commandes, produits, users, tickets, messages, actor, DateTime.UtcNow);
            return View(dashboard);
        }

        // GET: Admin/ContactMessages
        public async Task<IActionResult> ContactMessages()
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var messages = await _contactService.GetAllAsync();
            return View(messages);
        }

        // POST: Admin/MarkMessageAsRead/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkMessageAsRead(string id)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            await _contactService.MarkAsReadAsync(id);
            return RedirectToAction("ContactMessages");
        }

        // POST: Admin/DeleteContactMessage/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteContactMessage(string id)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            await _contactService.DeleteAsync(id);
            TempData["Success"] = "Message supprimé!";
            return RedirectToAction("ContactMessages");
        }

        // GET: Admin/DeliverySettings
        public async Task<IActionResult> DeliverySettings()
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var settings = await _settingsService.GetSettingsAsync();
            ViewBag.Settings = settings;

            return View();
        }

        // POST: Admin/UpdateDeliverySettings
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateDeliverySettings(decimal fraisLivraisonDefault, decimal montantMinLivraisonGratuite, string? notes)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            if (fraisLivraisonDefault < 0 || montantMinLivraisonGratuite < 0)
            {
                TempData["Error"] = "Les montants ne peuvent pas être négatifs!";
                return RedirectToAction("DeliverySettings");
            }

            var settings = new Settings
            {
                FraisLivraisonDefault = fraisLivraisonDefault,
                MontantMinLivraisonGratuite = montantMinLivraisonGratuite,
                DateModification = DateTime.Now,
                Notes = notes
            };

            await _settingsService.UpdateSettingsAsync(settings);

            TempData["Success"] = $"Paramètres de livraison mis à jour! Frais: {fraisLivraisonDefault} DH, Gratuit à partir de {montantMinLivraisonGratuite} DH";
            return RedirectToAction("DeliverySettings");
        }
    }
}
