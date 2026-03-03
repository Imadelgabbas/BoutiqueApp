using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;

namespace BoutiqueApp.Controllers
{
    public class PaiementController : Controller
    {
        private readonly IPaiementService _paiementService;
        private readonly ICommandeService _commandeService;
        private readonly ILogService _logService;

        public PaiementController(
            IPaiementService paiementService, 
            ICommandeService commandeService,
            ILogService logService)
        {
            _paiementService = paiementService;
            _commandeService = commandeService;
            _logService = logService;
        }

        // GET: Paiement (Client - ses paiements)
        public async Task<IActionResult> Index()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            var paiements = await _paiementService.GetByUserIdAsync(userId);
            return View(paiements);
        }

        // GET: Paiement/All (Admin only)
        public async Task<IActionResult> All()
        {
            if (HttpContext.Session.GetString("UserRole") != "Admin")
            {
                return RedirectToAction("Login", "Users");
            }

            var paiements = await _paiementService.GetAllAsync();
            return View(paiements);
        }

        // GET: Paiement/PendingSurPlace (Admin - paiements sur place en attente)
        public async Task<IActionResult> PendingSurPlace()
        {
            if (HttpContext.Session.GetString("UserRole") != "Admin")
            {
                return RedirectToAction("Login", "Users");
            }

            var paiements = await _paiementService.GetByStatutAsync("AttenteConfirmation");
            return View(paiements);
        }

        // GET: Paiement/Details/5
        public async Task<IActionResult> Details(string id)
        {
            var userId = HttpContext.Session.GetString("UserId");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            var paiement = await _paiementService.GetByIdAsync(id);
            if (paiement == null)
            {
                return NotFound();
            }

            if (userRole != "Admin" && paiement.UserId != userId)
            {
                return Forbid();
            }

            var commande = await _commandeService.GetByIdAsync(paiement.CommandeId);
            ViewBag.Commande = commande;

            return View(paiement);
        }

        // GET: Paiement/PayOnline/5
        public async Task<IActionResult> PayOnline(string commandeId)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            var commande = await _commandeService.GetByIdAsync(commandeId);
            if (commande == null)
            {
                return NotFound();
            }

            if (commande.UserId != userId)
            {
                return Forbid();
            }

            return View(commande);
        }

        // POST: Paiement/ProcessOnlinePayment
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ProcessOnlinePayment(
            string commandeId, 
            string numeroCarte, 
            string nomTitulaire, 
            string dateExpiration, 
            string cvv)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            var commande = await _commandeService.GetByIdAsync(commandeId);
            if (commande == null)
            {
                return NotFound();
            }

            // Simulation de validation de carte (offline test)
            // En production, utiliser un vrai service de paiement
            var paiement = new Paiement
            {
                CommandeId = commandeId,
                UserId = userId,
                Montant = commande.Total,
                MethodePaiement = "CarteEnLigne",
                TypePaiement = "EnLigne",
                Statut = "Complete",
                NumeroCarte = numeroCarte.Substring(numeroCarte.Length - 4), // Garder seulement les 4 derniers chiffres
                NomTitulaire = nomTitulaire,
                DateExpiration = dateExpiration,
                DateConfirmation = DateTime.Now
            };

            await _paiementService.CreateAsync(paiement);
            await _commandeService.UpdateStatutPaiementAsync(commandeId, "Paye");
            await _commandeService.UpdateStatutAsync(commandeId, "EnPreparation");

            await _logService.CreateAsync(new Log
            {
                UserId = userId,
                UserName = HttpContext.Session.GetString("UserEmail"),
                Action = "Paiement en ligne",
                Description = $"Paiement en ligne effectué pour commande {commande.NumeroCommande}",
                Entite = "Paiement",
                EntiteId = paiement.Id
            });

            TempData["Success"] = "Paiement effectué avec succès!";
            return RedirectToAction("Details", new { id = paiement.Id });
        }

        // POST: Paiement/PaySurPlace
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PaySurPlace(string commandeId)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            var commande = await _commandeService.GetByIdAsync(commandeId);
            if (commande == null)
            {
                return NotFound();
            }

            var paiement = new Paiement
            {
                CommandeId = commandeId,
                UserId = userId,
                Montant = commande.Total,
                MethodePaiement = "SurPlace",
                TypePaiement = "SurPlace",
                Statut = "AttenteConfirmation"
            };

            await _paiementService.CreateAsync(paiement);
            await _commandeService.UpdateStatutPaiementAsync(commandeId, "EnAttente");

            await _logService.CreateAsync(new Log
            {
                UserId = userId,
                UserName = HttpContext.Session.GetString("UserEmail"),
                Action = "Paiement sur place demandé",
                Description = $"Paiement sur place demandé pour commande {commande.NumeroCommande}",
                Entite = "Paiement",
                EntiteId = paiement.Id
            });

            TempData["Success"] = "Votre commande est en attente de paiement sur place. Vous recevrez une confirmation après le paiement.";
            return RedirectToAction("Details", new { id = paiement.Id });
        }

        // POST: Paiement/ConfirmSurPlace/5 (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmSurPlace(string id)
        {
            if (HttpContext.Session.GetString("UserRole") != "Admin")
            {
                return RedirectToAction("Login", "Users");
            }

            var paiement = await _paiementService.GetByIdAsync(id);
            if (paiement == null)
            {
                return NotFound();
            }

            await _paiementService.UpdateStatutAsync(id, "Complete");
            await _commandeService.UpdateStatutPaiementAsync(paiement.CommandeId, "Paye");
            await _commandeService.UpdateStatutAsync(paiement.CommandeId, "EnPreparation");

            await _logService.CreateAsync(new Log
            {
                UserId = HttpContext.Session.GetString("UserId"),
                UserName = HttpContext.Session.GetString("UserEmail"),
                Action = "Confirmation paiement sur place",
                Description = $"Paiement sur place confirmé: {paiement.Reference}",
                Entite = "Paiement",
                EntiteId = id
            });

            TempData["Success"] = "Paiement confirmé!";
            return RedirectToAction("PendingSurPlace");
        }
    }
}
