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
        private readonly INotificationService _notificationService;
        private const string PendingStatus = "EnAttente";
        private const string ApprovalInProgressStatus = "ValidationStock";
        private const string ApprovedStatus = "Approuvee";
        private const string RejectedStatus = "Refusee";
        private const string CancelledStatus = "Annulee";
        private const string DeliveredStatus = "Livree";

        public CommandesController(
            ICommandeService commandeService, 
            IPanierService panierService,
            IUserService userService,
            IProduitService produitService,
            ILogService logService,
            IPaiementService paiementService,
            ISettingsService settingsService,
            INotificationService notificationService)
        {
            _commandeService = commandeService;
            _panierService = panierService;
            _userService = userService;
            _produitService = produitService;
            _logService = logService;
            _paiementService = paiementService;
            _settingsService = settingsService;
            _notificationService = notificationService;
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
            ViewBag.Livreurs = await GetActiveLivreursAsync();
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

            var canAccessAdmin = RolePermissions.CanAccessAdmin(userRole);

            // VÃ©rifier que l'utilisateur peut voir cette commande
            if (!canAccessAdmin && commande.UserId != userId)
            {
                return Forbid();
            }

            if (canAccessAdmin)
            {
                ViewBag.Livreurs = await GetActiveLivreursAsync();
            }

            return View(commande);
        }

        // GET: Commandes/Create
        [HttpGet]
        public async Task<IActionResult> Create()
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

            var settings = await _settingsService.GetSettingsAsync() ?? new Settings();
            var model = await BuildCheckoutViewModelAsync(
                userId,
                panier,
                settings,
                new CheckoutViewModel(),
                prefillProfileValues: true);
            return View("~/Views/Panier/Checkout.cshtml", model);
        }

        // POST: Commandes/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CheckoutViewModel model)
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

            var settings = await _settingsService.GetSettingsAsync() ?? new Settings();
            model = await BuildCheckoutViewModelAsync(
                userId,
                panier,
                settings,
                model,
                prefillProfileValues: false);

            if (!ModelState.IsValid)
            {
                return View("~/Views/Panier/Checkout.cshtml", model);
            }

            var user = await _userService.GetByIdAsync(userId);
            var stockValidationErrors = await ValidatePanierStockAsync(panier);

            if (stockValidationErrors.Count > 0)
            {
                ModelState.AddModelError(string.Empty, stockValidationErrors[0]);
                TempData["Error"] = stockValidationErrors[0];
                return View("~/Views/Panier/Checkout.cshtml", model);
            }

            var fraisLivraison = panier.Total >= settings.MontantMinLivraisonGratuite 
                ? 0 
                : settings.FraisLivraisonDefault;

            var commande = new Commande
            {
                UserId = userId,
                NomClient = $"{user?.Prenom} {user?.Nom}",
                EmailClient = user?.Email,
                TelephoneClient = model.Telephone.Trim(),
                AdresseLivraison = model.AdresseLivraison.Trim(),
                VilleLivraison = model.VilleLivraison.Trim(),
                CodePostalLivraison = string.IsNullOrWhiteSpace(model.CodePostalLivraison) ? null : model.CodePostalLivraison.Trim(),
                Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim(),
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
            await CreateOrderCreatedNotificationsAsync(commande);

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

            if (!IsPendingStatus(commande.Statut))
            {
                TempData["Error"] = string.Equals(commande.Statut, ApprovedStatus, StringComparison.OrdinalIgnoreCase)
                    ? "Cette commande est deja approuvee."
                    : "Cette commande a deja ete traitee et ne peut plus etre approuvee.";
                return RedirectToAction("Pending");
            }

            var approvalResult = await ApprovePendingCommandeAsync(commande);
            if (!approvalResult.Success)
            {
                TempData["Error"] = approvalResult.ErrorMessage;
                return RedirectToAction("Pending");
            }

            await CreateOrderStatusNotificationAsync(commande, ApprovedStatus);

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

            if (!IsPendingStatus(commande.Statut))
            {
                TempData["Error"] = "Cette commande a deja ete traitee et ne peut plus etre refusee.";
                return RedirectToAction("Pending");
            }

            var rejectionStarted = await _commandeService.TryUpdateStatutAsync(id, PendingStatus, RejectedStatus);
            if (!rejectionStarted)
            {
                TempData["Error"] = "Cette commande a deja ete traitee et ne peut plus etre refusee.";
                return RedirectToAction("Pending");
            }

            commande.Statut = RejectedStatus;
            commande.Notes = motif ?? "Commande refusÃ©e par l'administrateur";
            await _commandeService.UpdateAsync(id, commande);
            await CreateOrderStatusNotificationAsync(commande, RejectedStatus);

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

            if (string.Equals(statut, ApprovedStatus, StringComparison.OrdinalIgnoreCase))
            {
                if (!IsPendingStatus(commande.Statut))
                {
                    TempData["Error"] = string.Equals(commande.Statut, ApprovedStatus, StringComparison.OrdinalIgnoreCase)
                        ? "Cette commande est deja approuvee."
                        : "Cette commande a deja ete traitee et ne peut plus etre approuvee.";
                    return RedirectToAction("All");
                }

                var approvalResult = await ApprovePendingCommandeAsync(commande);
                if (!approvalResult.Success)
                {
                    TempData["Error"] = approvalResult.ErrorMessage;
                    return RedirectToAction("All");
                }

                await CreateOrderStatusNotificationAsync(commande, ApprovedStatus);
            }
            else if (statut == DeliveredStatus)
            {
                if (IsPendingStatus(commande.Statut))
                {
                    TempData["Error"] = "La commande doit etre approuvee avant d'etre marquee comme livree.";
                    return RedirectToAction("All");
                }

                await _commandeService.UpdateStatutAsync(id, statut);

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

                if (!string.Equals(commande.Statut, DeliveredStatus, StringComparison.OrdinalIgnoreCase))
                {
                    await CreateOrderStatusNotificationAsync(commande, DeliveredStatus);
                }
            }
            else
            {
                if (ShouldReturnStockOnCancellation(commande.Statut, statut))
                {
                    var stockReturnResult = await ReturnCommandeStockAsync(commande);
                    if (!stockReturnResult.Success)
                    {
                        TempData["Error"] = stockReturnResult.ErrorMessage;
                        return RedirectToAction("All");
                    }
                }

                await _commandeService.UpdateStatutAsync(id, statut);
                if (!string.Equals(commande.Statut, statut, StringComparison.OrdinalIgnoreCase))
                {
                    await CreateOrderStatusNotificationAsync(commande, statut);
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

        // POST: Commandes/AssignLivreur (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignLivreur(string id, string livreurId, string? returnTo)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            if (string.IsNullOrWhiteSpace(id))
            {
                TempData["Error"] = "Commande invalide.";
                return RedirectAfterLivreurAssignment(id, returnTo);
            }

            var commande = await _commandeService.GetByIdAsync(id);
            if (commande == null)
            {
                return NotFound();
            }

            if (!IsAssignableToLivreurStatus(commande.Statut))
            {
                TempData["Error"] = "Seules les commandes confirmees peuvent etre assignees a un livreur.";
                return RedirectAfterLivreurAssignment(id, returnTo);
            }

            if (string.IsNullOrWhiteSpace(livreurId))
            {
                TempData["Error"] = "Veuillez choisir un livreur.";
                return RedirectAfterLivreurAssignment(id, returnTo);
            }

            var livreur = await _userService.GetByIdAsync(livreurId);
            if (livreur == null || !livreur.Actif || !RolePermissions.IsLivreur(livreur.Role))
            {
                TempData["Error"] = "Le livreur choisi n'est pas valide.";
                return RedirectAfterLivreurAssignment(id, returnTo);
            }

            var livreurNom = $"{livreur.Prenom} {livreur.Nom}".Trim();
            if (string.IsNullOrWhiteSpace(livreurNom))
            {
                livreurNom = livreur.Email;
            }

            await _commandeService.AssignLivreurAsync(id, livreur.Id!, livreurNom);

            await _logService.CreateAsync(new Log
            {
                UserId = HttpContext.Session.GetString("UserId"),
                UserName = HttpContext.Session.GetString("UserEmail"),
                Action = "Assignation livreur commande",
                Description = $"Commande {commande.NumeroCommande} assignee a {livreurNom}",
                Entite = "Commande",
                EntiteId = id
            });

            TempData["Success"] = $"Commande {commande.NumeroCommande} assignee a {livreurNom}.";
            return RedirectAfterLivreurAssignment(id, returnTo);
        }

        private async Task CreateOrderCreatedNotificationsAsync(Commande commande)
        {
            await CreateNotificationSafelyAsync(() => _notificationService.CreateForAdminAsync(
                "Nouvelle commande",
                "Une nouvelle commande est en attente de confirmation",
                commande));

            await CreateNotificationSafelyAsync(() => _notificationService.CreateForUserAsync(
                commande.UserId,
                "Commande reçue",
                "Votre commande est en attente de confirmation",
                commande));
        }

        private async Task CreateOrderStatusNotificationAsync(Commande commande, string statut)
        {
            var notification = BuildOrderStatusNotification(statut);
            if (notification == null)
            {
                return;
            }

            await CreateNotificationSafelyAsync(() => _notificationService.CreateForUserAsync(
                commande.UserId,
                notification.Value.Title,
                notification.Value.Message,
                commande));
        }

        private static (string Title, string Message)? BuildOrderStatusNotification(string statut)
        {
            return statut switch
            {
                ApprovedStatus => ("Commande confirmée", "Votre commande a été confirmée"),
                "Expediee" => ("Commande en livraison", "Votre commande est en cours de livraison"),
                DeliveredStatus => ("Commande livrée", "Votre commande a été livrée"),
                RejectedStatus => ("Commande refusée", "Votre commande a été refusée"),
                CancelledStatus => ("Commande annulée", "Votre commande a été annulée"),
                _ => null
            };
        }

        private static async Task CreateNotificationSafelyAsync(Func<Task> createNotification)
        {
            try
            {
                await createNotification();
            }
            catch
            {
                // Les notifications ne doivent pas bloquer le flux de commande existant.
            }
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

        private async Task<List<User>> GetActiveLivreursAsync()
        {
            var users = await _userService.GetAllAsync();
            return users
                .Where(user => user.Actif && RolePermissions.IsLivreur(user.Role))
                .OrderBy(user => user.Prenom)
                .ThenBy(user => user.Nom)
                .ToList();
        }

        private IActionResult RedirectAfterLivreurAssignment(string? commandeId, string? returnTo)
        {
            if (string.Equals(returnTo, "All", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(commandeId))
            {
                return RedirectToAction("All");
            }

            return RedirectToAction("Details", new { id = commandeId });
        }

        private static string BuildVariantLabel(string? couleur, string? taille)
        {
            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(couleur))
            {
                parts.Add($"couleur {couleur.Trim()}");
            }

            if (!string.IsNullOrWhiteSpace(taille))
            {
                parts.Add($"taille {taille.Trim()}");
            }

            return parts.Count > 0 ? string.Join(" / ", parts) : "stock global";
        }

        private async Task<(bool Success, string? ErrorMessage)> ApprovePendingCommandeAsync(Commande commande)
        {
            if (string.IsNullOrWhiteSpace(commande.Id))
            {
                return (false, "Commande invalide.");
            }

            var approvalStarted = await _commandeService.TryUpdateStatutAsync(
                commande.Id,
                PendingStatus,
                ApprovalInProgressStatus);

            if (!approvalStarted)
            {
                var refreshedCommande = await _commandeService.GetByIdAsync(commande.Id);
                return (false, BuildApprovalUnavailableMessage(refreshedCommande?.Statut));
            }

            var stockDecremented = false;
            try
            {
                var approvalResult = await TryApproveCommandeStockAsync(commande);
                if (!approvalResult.Success)
                {
                    await _commandeService.UpdateStatutAsync(commande.Id, PendingStatus);
                    return approvalResult;
                }

                stockDecremented = true;
                await _commandeService.UpdateStatutAsync(commande.Id, ApprovedStatus);
                return (true, null);
            }
            catch
            {
                if (stockDecremented)
                {
                    await ReturnCommandeStockAsync(commande);
                }

                await _commandeService.UpdateStatutAsync(commande.Id, PendingStatus);
                throw;
            }
        }

        private async Task<(bool Success, string? ErrorMessage)> TryApproveCommandeStockAsync(Commande commande)
        {
            var stockValidationErrors = await ValidateCommandeStockAsync(commande);
            if (stockValidationErrors.Count > 0)
            {
                return (false, stockValidationErrors[0]);
            }

            var decrementedRequests = new List<CommandeStockRequest>();
            foreach (var request in BuildCommandeStockRequests(commande))
            {
                var stockUpdated = await _produitService.DecrementVariantStockAsync(
                    request.ProduitId,
                    request.Couleur,
                    request.Taille,
                    request.Quantite);

                if (stockUpdated)
                {
                    decrementedRequests.Add(request);
                    continue;
                }

                foreach (var decrementedRequest in decrementedRequests.AsEnumerable().Reverse())
                {
                    await _produitService.IncrementVariantStockAsync(
                        decrementedRequest.ProduitId,
                        decrementedRequest.Couleur,
                        decrementedRequest.Taille,
                        decrementedRequest.Quantite);
                }

                var produit = await _produitService.GetByIdAsync(request.ProduitId);
                if (produit == null)
                {
                    return (false, $"Le produit '{request.NomProduit}' est introuvable.");
                }

                produit.NormalizeInventoryData();
                var stockDisponible = produit.GetStockForVariant(request.Couleur, request.Taille);
                return (false, BuildStockInsufficientMessage(
                    request.NomProduit,
                    request.Couleur,
                    request.Taille,
                    stockDisponible,
                    request.Quantite));
            }

            return (true, null);
        }

        private async Task<(bool Success, string? ErrorMessage)> ReturnCommandeStockAsync(Commande commande)
        {
            foreach (var request in BuildCommandeStockRequests(commande))
            {
                var stockUpdated = await _produitService.IncrementVariantStockAsync(
                    request.ProduitId,
                    request.Couleur,
                    request.Taille,
                    request.Quantite);

                if (!stockUpdated)
                {
                    return (false, $"Impossible de remettre le stock pour '{request.NomProduit}'.");
                }
            }

            return (true, null);
        }

        private async Task<List<string>> ValidateCommandeStockAsync(Commande commande)
        {
            return await ValidateStockRequestsAsync(BuildCommandeStockRequests(commande));
        }

        private async Task<List<string>> ValidatePanierStockAsync(Panier panier)
        {
            return await ValidateStockRequestsAsync(BuildPanierStockRequests(panier));
        }

        private async Task<List<string>> ValidateStockRequestsAsync(IEnumerable<CommandeStockRequest> stockRequests)
        {
            var stockValidationErrors = new List<string>();

            foreach (var request in stockRequests)
            {
                var produit = await _produitService.GetByIdAsync(request.ProduitId);
                if (produit == null)
                {
                    stockValidationErrors.Add($"Le produit '{request.NomProduit}' est introuvable.");
                    continue;
                }

                produit.NormalizeInventoryData();
                var stockDisponible = produit.GetStockForVariant(request.Couleur, request.Taille);
                if (request.Quantite > stockDisponible)
                {
                    stockValidationErrors.Add(BuildStockInsufficientMessage(
                        request.NomProduit,
                        request.Couleur,
                        request.Taille,
                        stockDisponible,
                        request.Quantite));
                }
            }

            return stockValidationErrors;
        }

        private static List<CommandeStockRequest> BuildPanierStockRequests(Panier panier)
        {
            var requestsByKey = new Dictionary<string, CommandeStockRequest>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in panier.Items ?? new List<PanierItem>())
            {
                if (item == null || string.IsNullOrWhiteSpace(item.ProduitId) || item.Quantite <= 0)
                {
                    continue;
                }

                var normalizedColor = NormalizeOrderValue(item.Couleur);
                var normalizedSize = NormalizeOrderValue(item.Taille);
                var key = $"{item.ProduitId}::{normalizedColor}::{normalizedSize}";

                if (!requestsByKey.TryGetValue(key, out var request))
                {
                    request = new CommandeStockRequest
                    {
                        ProduitId = item.ProduitId,
                        NomProduit = item.NomProduit,
                        Couleur = normalizedColor,
                        Taille = normalizedSize,
                        Quantite = 0
                    };
                    requestsByKey[key] = request;
                }

                request.Quantite += item.Quantite;
            }

            return requestsByKey.Values.ToList();
        }

        private static List<CommandeStockRequest> BuildCommandeStockRequests(Commande commande)
        {
            var requestsByKey = new Dictionary<string, CommandeStockRequest>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in commande.Items ?? new List<CommandeItem>())
            {
                if (item == null || string.IsNullOrWhiteSpace(item.ProduitId) || item.Quantite <= 0)
                {
                    continue;
                }

                var normalizedColor = NormalizeOrderValue(item.Couleur);
                var normalizedSize = NormalizeOrderValue(item.Taille);
                var key = $"{item.ProduitId}::{normalizedColor}::{normalizedSize}";

                if (!requestsByKey.TryGetValue(key, out var request))
                {
                    request = new CommandeStockRequest
                    {
                        ProduitId = item.ProduitId,
                        NomProduit = item.NomProduit,
                        Couleur = normalizedColor,
                        Taille = normalizedSize,
                        Quantite = 0
                    };
                    requestsByKey[key] = request;
                }

                request.Quantite += item.Quantite;
            }

            return requestsByKey.Values.ToList();
        }

        private static string BuildStockInsufficientMessage(string nomProduit, string? couleur, string? taille, int stockDisponible, int quantiteDemandee)
        {
            var variantLabel = BuildVariantLabel(couleur, taille);
            return string.Equals(variantLabel, "stock global", StringComparison.OrdinalIgnoreCase)
                ? $"Stock insuffisant pour '{nomProduit}'. Disponible: {stockDisponible}. Quantite demandee: {quantiteDemandee}."
                : $"Stock insuffisant pour {variantLabel} sur '{nomProduit}'. Disponible: {stockDisponible}. Quantite demandee: {quantiteDemandee}.";
        }

        private static string BuildApprovalUnavailableMessage(string? statut)
        {
            if (string.Equals(statut, ApprovedStatus, StringComparison.OrdinalIgnoreCase))
            {
                return "Cette commande est deja approuvee.";
            }

            if (string.Equals(statut, ApprovalInProgressStatus, StringComparison.OrdinalIgnoreCase))
            {
                return "Cette commande est deja en cours d'approbation. Rafraichissez la liste dans un instant.";
            }

            return "Cette commande a deja ete traitee et ne peut plus etre approuvee.";
        }

        private static bool IsPendingStatus(string? statut)
        {
            return string.Equals(statut, PendingStatus, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsAssignableToLivreurStatus(string? statut)
        {
            return string.Equals(statut, ApprovedStatus, StringComparison.OrdinalIgnoreCase)
                || string.Equals(statut, "Confirmée", StringComparison.OrdinalIgnoreCase)
                || string.Equals(statut, "Confirmee", StringComparison.OrdinalIgnoreCase);
        }

        private static bool ShouldReturnStockOnCancellation(string? currentStatus, string? nextStatus)
        {
            return string.Equals(nextStatus, CancelledStatus, StringComparison.OrdinalIgnoreCase)
                && HasReservedStock(currentStatus);
        }

        private static bool HasReservedStock(string? statut)
        {
            return string.Equals(statut, ApprovedStatus, StringComparison.OrdinalIgnoreCase)
                || string.Equals(statut, "Payee", StringComparison.OrdinalIgnoreCase)
                || string.Equals(statut, "EnPreparation", StringComparison.OrdinalIgnoreCase)
                || string.Equals(statut, "Expediee", StringComparison.OrdinalIgnoreCase)
                || string.Equals(statut, DeliveredStatus, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeOrderValue(string? value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? string.Empty
                : string.Join(" ", value.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim();
        }

        private async Task<CheckoutViewModel> BuildCheckoutViewModelAsync(
            string userId,
            Panier panier,
            Settings? settings,
            CheckoutViewModel model,
            bool prefillProfileValues)
        {
            var user = await _userService.GetByIdAsync(userId);
            var resolvedSettings = settings ?? new Settings();

            model.Panier = panier;
            model.FraisLivraison = panier.Total >= resolvedSettings.MontantMinLivraisonGratuite
                ? 0m
                : resolvedSettings.FraisLivraisonDefault;
            model.MontantMinLivraisonGratuite = resolvedSettings.MontantMinLivraisonGratuite;

            if (prefillProfileValues
                && string.IsNullOrWhiteSpace(model.Telephone)
                && !string.IsNullOrWhiteSpace(user?.Telephone))
            {
                model.Telephone = user.Telephone.Trim();
            }

            return model;
        }

        private sealed class CommandeStockRequest
        {
            public string ProduitId { get; set; } = string.Empty;

            public string NomProduit { get; set; } = string.Empty;

            public string? Couleur { get; set; }

            public string? Taille { get; set; }

            public int Quantite { get; set; }
        }
    }
}
