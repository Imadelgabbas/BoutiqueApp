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

            // Données existantes
            ViewBag.TotalCommandes = commandes.Count;
            ViewBag.CommandesEnAttente = commandes.Count(c => c.Statut == "EnAttente");
            ViewBag.TotalProduits = produits.Count;
            ViewBag.ProduitsActifs = produits.Count(p => p.Actif);
            ViewBag.TotalClients = users.Count(u => RolePermissions.IsStandardUser(u.Role));

            var collectedOrders = commandes.Where(c => c.DateEncaissement != null).ToList();
            ViewBag.TotalPaiements = collectedOrders.Sum(c => c.MontantEncaisse);
            ViewBag.RevenusReels = collectedOrders.Where(c => c.DateRemiseFonds != null).Sum(c => c.MontantEncaisse);
            ViewBag.FondsARemettre = collectedOrders.Where(c => c.DateRemiseFonds == null).Sum(c => c.MontantEncaisse);
            ViewBag.PaiementsEnAttente = commandes.Count(c => c.Statut == "Livree" && !DeliveryWorkflow.HasRecordedPayment(c));
            ViewBag.TicketsOuverts = tickets.Count(t => t.Statut == "Ouvert" || t.Statut == "EnCours");
            ViewBag.MessagesNonLus = messages.Count;

            // ✅ Dernières commandes (ordonnées par date récente)
            ViewBag.DernieresCommandes = commandes
                .OrderByDescending(c => c.DateCommande)
                .Take(5)
                .ToList();
            
            ViewBag.DerniersTickets = tickets.Where(t => t.Statut != "Ferme").Take(5).ToList();
            ViewBag.DerniersMessages = messages.Take(5).ToList();

            // ✅ Stock faible : produits avec StockTotal <= 3 avec variantes
            var produitsStockFaible = produits
                .Where(p => p.StockTotal <= 3 && p.StockTotal > 0)
                .OrderBy(p => p.StockTotal)
                .Take(10)
                .ToList();
            ViewBag.ProduitsStockFaible = produitsStockFaible;

            // ✅ Produits épuisés
            int produitsEpuises = produits.Count(p => p.EstEpuise);
            ViewBag.ProduitsEpuises = produitsEpuises;

            // ✅ Top 5 produits vendus : calculer à partir des commandes validées/livrées
            var topProduitsVendus = new List<dynamic>();
            var produitsCommandees = new Dictionary<string, (string Nom, int QuantiteTotal, decimal RevenueTotal)>();

            foreach (var commande in commandes.Where(c => c.Statut == "Livree" || c.Statut == "Approuvee"))
            {
                foreach (var item in commande.Items)
                {
                    string cle = item.ProduitId;
                    if (produitsCommandees.ContainsKey(cle))
                    {
                        var existing = produitsCommandees[cle];
                        produitsCommandees[cle] = (
                            existing.Nom,
                            existing.QuantiteTotal + item.Quantite,
                            existing.RevenueTotal + (item.Prix * item.Quantite)
                        );
                    }
                    else
                    {
                        produitsCommandees[cle] = (item.NomProduit, item.Quantite, item.Prix * item.Quantite);
                    }
                }
            }

            ViewBag.TopProduitsVendus = produitsCommandees
                .OrderByDescending(x => x.Value.QuantiteTotal)
                .Take(5)
                .Select(x => new
                {
                    Nom = x.Value.Nom,
                    QuantiteVendue = x.Value.QuantiteTotal,
                    RevenueGenere = x.Value.RevenueTotal,
                    ProduitId = x.Key
                })
                .ToList();

            // ✅ Alertes pour les notifications
            int alertesStock = produitsEpuises + produitsStockFaible.Count;
            int nouvellesCommandesEnAttente = ViewBag.CommandesEnAttente;
            int alertesTotal = alertesStock + nouvellesCommandesEnAttente + ViewBag.TicketsOuverts + ViewBag.MessagesNonLus;
            ViewBag.AlertesTotal = alertesTotal;
            ViewBag.AlertesStock = alertesStock;

            return View();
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
