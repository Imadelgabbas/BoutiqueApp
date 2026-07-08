using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;

namespace BoutiqueApp.Controllers
{
    public class LivreurController : Controller
    {
        private readonly ICommandeService _commandeService;
        private static readonly string[] ConfirmedDeliveryStatuses = { "Approuvee", "Confirmée", "Confirmee" };
        private static readonly string[] DeliveryInProgressStatuses = { "Expediee", "LivraisonEnCours" };

        public LivreurController(ICommandeService commandeService)
        {
            _commandeService = commandeService;
        }

        public async Task<IActionResult> Index()
        {
            return await DashboardViewAsync();
        }

        public async Task<IActionResult> Dashboard()
        {
            return await DashboardViewAsync();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StartDelivery(string id)
        {
            var accessResult = GetLivreurAccessResult(out var livreurId);
            if (accessResult != null)
            {
                return accessResult;
            }

            var commande = await _commandeService.GetByIdAsync(id);
            if (commande == null)
            {
                return NotFound();
            }

            if (!IsAssignedToLivreur(commande, livreurId))
            {
                return Forbid();
            }

            if (!IsConfirmedDeliveryStatus(commande.Statut))
            {
                TempData["Error"] = "Cette commande ne peut pas encore etre demarree.";
                return RedirectToAction("Index");
            }

            var updated = await _commandeService.StartLivreurDeliveryAsync(id, livreurId);
            TempData[updated ? "Success" : "Error"] = updated
                ? $"Livraison demarree pour la commande {commande.NumeroCommande}."
                : "La livraison n'a pas pu etre demarree. Actualisez la page et reessayez.";

            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkDelivered(string id, bool paiementEncaisse)
        {
            var accessResult = GetLivreurAccessResult(out var livreurId);
            if (accessResult != null)
            {
                return accessResult;
            }

            var commande = await _commandeService.GetByIdAsync(id);
            if (commande == null)
            {
                return NotFound();
            }

            if (!IsAssignedToLivreur(commande, livreurId))
            {
                return Forbid();
            }

            if (!IsDeliveryInProgressStatus(commande.Statut))
            {
                TempData["Error"] = "Cette commande doit etre en livraison avant d'etre marquee comme livree.";
                return RedirectToAction("Index");
            }

            var updated = await _commandeService.MarkLivreurDeliveredAsync(id, livreurId, paiementEncaisse);
            TempData[updated ? "Success" : "Error"] = updated
                ? $"Commande {commande.NumeroCommande} marquee comme livree."
                : "La commande n'a pas pu etre marquee comme livree. Actualisez la page et reessayez.";

            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkFailed(string id, string noteLivraison)
        {
            var accessResult = GetLivreurAccessResult(out var livreurId);
            if (accessResult != null)
            {
                return accessResult;
            }

            noteLivraison = (noteLivraison ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(noteLivraison))
            {
                TempData["Error"] = "La note de livraison est obligatoire pour declarer un echec.";
                return RedirectToAction("Index");
            }

            var commande = await _commandeService.GetByIdAsync(id);
            if (commande == null)
            {
                return NotFound();
            }

            if (!IsAssignedToLivreur(commande, livreurId))
            {
                return Forbid();
            }

            if (!IsDeliveryInProgressStatus(commande.Statut))
            {
                TempData["Error"] = "Cette commande doit etre en livraison avant de declarer un echec.";
                return RedirectToAction("Index");
            }

            var updated = await _commandeService.MarkLivreurFailedAsync(id, livreurId, noteLivraison);
            TempData[updated ? "Success" : "Error"] = updated
                ? $"Echec de livraison enregistre pour la commande {commande.NumeroCommande}."
                : "L'echec de livraison n'a pas pu etre enregistre. Actualisez la page et reessayez.";

            return RedirectToAction("Index");
        }

        private async Task<IActionResult> DashboardViewAsync()
        {
            var accessResult = GetLivreurAccessResult(out var livreurId);
            if (accessResult != null)
            {
                return accessResult;
            }

            var commandes = await _commandeService.GetByLivreurIdAsync(livreurId);
            return View("Index", commandes);
        }

        private IActionResult? GetLivreurAccessResult(out string livreurId)
        {
            livreurId = HttpContext.Session.GetString("UserId") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(livreurId))
            {
                return RedirectToAction("Login", "Users");
            }

            var userRole = HttpContext.Session.GetString("UserRole");
            return RolePermissions.IsLivreur(userRole) ? null : Forbid();
        }

        private static bool IsAssignedToLivreur(BoutiqueApp.Models.Commande commande, string livreurId)
        {
            return string.Equals(commande.LivreurId, livreurId, StringComparison.Ordinal);
        }

        private static bool IsConfirmedDeliveryStatus(string? status)
        {
            return ConfirmedDeliveryStatuses.Any(value => string.Equals(value, status, StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsDeliveryInProgressStatus(string? status)
        {
            return DeliveryInProgressStatuses.Any(value => string.Equals(value, status, StringComparison.OrdinalIgnoreCase));
        }
    }
}
