using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;

namespace BoutiqueApp.Controllers
{
    public class CommandesController : Controller
    {
        private readonly ICommandeService _commandeService;
        private readonly IPanierService _panierService;
        private readonly IUserService _userService;
        private readonly IProduitService _produitService;
        private readonly ILogService _logService;
        private readonly IPaiementService _paiementService;
        private readonly ISettingsService _settingsService;

        public CommandesController(
            ICommandeService commandeService, 
            IPanierService panierService,
            IUserService userService,
            IProduitService produitService,
            ILogService logService,
            IPaiementService paiementService,
            ISettingsService settingsService)
        {
            _commandeService = commandeService;
            _panierService = panierService;
            _userService = userService;
            _produitService = produitService;
            _logService = logService;
            _paiementService = paiementService;
            _settingsService = settingsService;
        }

        // GET: Commandes (Client - ses commandes)
        public async Task<IActionResult> Index()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            var commandes = await _commandeService.GetByUserIdAsync(userId);
            return View(commandes);
        }

        // GET: Commandes/All (Admin only)
        public async Task<IActionResult> All()
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var commandes = await _commandeService.GetAllAsync();
            return View(commandes);
        }

        // GET: Commandes/Pending (Admin - commandes en attente)
        public async Task<IActionResult> Pending()
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var commandes = await _commandeService.GetByStatutAsync("EnAttente");
            return View(commandes);
        }

        // GET: Commandes/Details/5
        public async Task<IActionResult> Details(string id)
        {
            var userId = HttpContext.Session.GetString("UserId");
            var userRole = HttpContext.Session.GetString("UserRole");
            
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            var commande = await _commandeService.GetByIdAsync(id);
            if (commande == null)
            {
                return NotFound();
            }

            // VÃ©rifier que l'utilisateur peut voir cette commande
            if (!RolePermissions.CanAccessAdmin(userRole) && commande.UserId != userId)
            {
                return Forbid();
            }

            return View(commande);
        }

        // POST: Commandes/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string adresseLivraison, string villeLivraison, string codePostalLivraison, string? notes)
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
                return RedirectToAction("Index", "Panier");
            }

            var user = await _userService.GetByIdAsync(userId);
            
            // Get current delivery settings
            var settings = await _settingsService.GetSettingsAsync();
            var fraisLivraison = panier.Total >= settings.MontantMinLivraisonGratuite 
                ? 0 
                : settings.FraisLivraisonDefault;

            var commande = new Commande
            {
                UserId = userId,
                NomClient = $"{user?.Prenom} {user?.Nom}",
                EmailClient = user?.Email,
                TelephoneClient = user?.Telephone,
                AdresseLivraison = adresseLivraison,
                VilleLivraison = villeLivraison,
                CodePostalLivraison = codePostalLivraison,
                Notes = notes,
                Items = panier.Items.Select(i => new CommandeItem
                {
                    ProduitId = i.ProduitId,
                    NomProduit = i.NomProduit,
                    Prix = i.Prix,
                    Quantite = i.Quantite,
                    Taille = i.Taille,
                    Couleur = i.Couleur
                }).ToList(),
                SousTotal = panier.Total,
                FraisLivraison = fraisLivraison,
                Statut = "EnAttente"
            };
            commande.Total = commande.SousTotal + commande.FraisLivraison;

            await _commandeService.CreateAsync(commande);
            await _panierService.ClearAsync(userId);

            await _logService.CreateAsync(new Log
            {
                UserId = userId,
                UserName = user?.Email,
                Action = "CrÃ©ation commande",
                Description = $"Commande crÃ©Ã©e: {commande.NumeroCommande}",
                Entite = "Commande",
                EntiteId = commande.Id
            });

            TempData["Success"] = $"Commande {commande.NumeroCommande} crÃ©Ã©e avec succÃ¨s! En attente de validation.";
            return RedirectToAction("Details", new { id = commande.Id });
        }

        // POST: Commandes/Approve/5 (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(string id)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var commande = await _commandeService.GetByIdAsync(id);
            if (commande == null)
            {
                return NotFound();
            }

            await _commandeService.UpdateStatutAsync(id, "Approuvee");

            await _logService.CreateAsync(new Log
            {
                UserId = HttpContext.Session.GetString("UserId"),
                UserName = HttpContext.Session.GetString("UserEmail"),
                Action = "Approbation commande",
                Description = $"Commande approuvÃ©e: {commande.NumeroCommande}",
                Entite = "Commande",
                EntiteId = id
            });

            TempData["Success"] = $"Commande {commande.NumeroCommande} approuvÃ©e!";
            return RedirectToAction("Pending");
        }

        // POST: Commandes/Reject/5 (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(string id, string? motif)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var commande = await _commandeService.GetByIdAsync(id);
            if (commande == null)
            {
                return NotFound();
            }

            commande.Statut = "Refusee";
            commande.Notes = motif ?? "Commande refusÃ©e par l'administrateur";
            await _commandeService.UpdateAsync(id, commande);

            await _logService.CreateAsync(new Log
            {
                UserId = HttpContext.Session.GetString("UserId"),
                UserName = HttpContext.Session.GetString("UserEmail"),
                Action = "Refus commande",
                Description = $"Commande refusÃ©e: {commande.NumeroCommande}. Motif: {motif}",
                Entite = "Commande",
                EntiteId = id
            });

            TempData["Success"] = $"Commande {commande.NumeroCommande} refusÃ©e!";
            return RedirectToAction("Pending");
        }

        // POST: Commandes/UpdateStatus/5 (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(string id, string statut)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var commande = await _commandeService.GetByIdAsync(id);
            if (commande == null)
            {
                return NotFound();
            }

            // Mettre Ã  jour le statut de la commande
            await _commandeService.UpdateStatutAsync(id, statut);

            // Si livrÃ©, rÃ©duire le stock et confirmer le paiement
            if (statut == "Livree")
            {
                // RÃ©duire le stock
                foreach (var item in commande.Items)
                {
                    await _produitService.UpdateStockAsync(item.ProduitId, -item.Quantite);
                }

                // Toujours mettre Ã  jour le statut de paiement de la commande Ã  "Paye"
                // Car si c'est livrÃ©, c'est que le paiement a Ã©tÃ© confirmÃ© (soit en ligne, soit sur place Ã  la livraison)
                if (commande.StatutPaiement != "Paye")
                {
                    await _commandeService.UpdateStatutPaiementAsync(id, "Paye");
                }

                // Mettre Ã  jour le paiement s'il existe
                var paiement = await _paiementService.GetByCommandeIdAsync(id);
                if (paiement != null && !string.IsNullOrEmpty(paiement.Id))
                {
                    if (paiement.Statut != "Complete")
                    {
                        await _paiementService.UpdateStatutAsync(paiement.Id, "Complete");
                    }
                    
                    // Mettre Ã  jour la date de confirmation du paiement
                    if (paiement.DateConfirmation == null)
                    {
                        paiement.DateConfirmation = DateTime.Now;
                        await _paiementService.UpdateAsync(paiement.Id, paiement);
                    }
                }
            }

            await _logService.CreateAsync(new Log
            {
                UserId = HttpContext.Session.GetString("UserId"),
                UserName = HttpContext.Session.GetString("UserEmail"),
                Action = "Mise Ã  jour statut commande",
                Description = $"Commande {commande.NumeroCommande} - Nouveau statut: {statut}",
                Entite = "Commande",
                EntiteId = id
            });

            TempData["Success"] = $"Statut de la commande mis Ã  jour!";
            return RedirectToAction("All");
        }

        // GET: Commandes/ChoosePayment/5
        public async Task<IActionResult> ChoosePayment(string id)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            var commande = await _commandeService.GetByIdAsync(id);
            if (commande == null)
            {
                return NotFound();
            }

            if (commande.UserId != userId)
            {
                return Forbid();
            }

            if (commande.Statut != "Approuvee")
            {
                TempData["Error"] = "Cette commande n'est pas encore approuvÃ©e.";
                return RedirectToAction("Details", new { id });
            }

            return View(commande);
        }

        // GET: Commandes/ManageLivraison/5 (Admin only)
        public async Task<IActionResult> ManageLivraison(string id)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var commande = await _commandeService.GetByIdAsync(id);
            if (commande == null)
            {
                return NotFound();
            }

            return View(commande);
        }

        // POST: Commandes/UpdateDeliveryPrice/5 (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateDeliveryPrice(string id, decimal nouveauPrix)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var commande = await _commandeService.GetByIdAsync(id);
            if (commande == null)
            {
                return NotFound();
            }

            if (nouveauPrix < 0)
            {
                TempData["Error"] = "Le prix de livraison ne peut pas Ãªtre nÃ©gatif!";
                return RedirectToAction("ManageLivraison", new { id });
            }

            var ancienPrix = commande.FraisLivraison;
            commande.FraisLivraison = nouveauPrix;
            commande.Total = commande.SousTotal + commande.FraisLivraison;

            await _commandeService.UpdateAsync(id, commande);

            await _logService.CreateAsync(new Log
            {
                UserId = HttpContext.Session.GetString("UserId"),
                UserName = HttpContext.Session.GetString("UserEmail"),
                Action = "Modification prix livraison",
                Description = $"Commande {commande.NumeroCommande} - Frais de livraison: {ancienPrix} DH â†’ {nouveauPrix} DH (Total: {commande.Total} DH)",
                Entite = "Commande",
                EntiteId = id
            });

            TempData["Success"] = $"Prix de livraison modifiÃ©: {ancienPrix} DH â†’ {nouveauPrix} DH. Nouveau total: {commande.Total} DH";
            return RedirectToAction("ManageLivraison", new { id });
        }
    }
}
