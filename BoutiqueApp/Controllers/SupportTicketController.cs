using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;

namespace BoutiqueApp.Controllers
{
    public class SupportTicketController : Controller
    {
        private readonly ISupportTicketService _ticketService;
        private readonly ICommandeService _commandeService;
        private readonly ILogService _logService;

        public SupportTicketController(
            ISupportTicketService ticketService, 
            ICommandeService commandeService,
            ILogService logService)
        {
            _ticketService = ticketService;
            _commandeService = commandeService;
            _logService = logService;
        }

        // GET: SupportTicket (Client - ses tickets)
        public async Task<IActionResult> Index()
        {
            var userId = HttpContext.Session.GetString("UserId");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            List<SupportTicket> tickets;
            if (RolePermissions.CanAccessAdmin(userRole))
            {
                tickets = await _ticketService.GetAllAsync();
            }
            else
            {
                tickets = await _ticketService.GetByUserIdAsync(userId);
            }

            return View(tickets);
        }

        // GET: SupportTicket/Details/5
        public async Task<IActionResult> Details(string id)
        {
            var userId = HttpContext.Session.GetString("UserId");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            var ticket = await _ticketService.GetByIdAsync(id);
            if (ticket == null)
            {
                return NotFound();
            }

            if (!RolePermissions.CanAccessAdmin(userRole) && ticket.UserId != userId)
            {
                return Forbid();
            }

            return View(ticket);
        }

        // GET: SupportTicket/Create
        public async Task<IActionResult> Create(string? commandeId)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            var commandes = await _commandeService.GetByUserIdAsync(userId);
            ViewBag.Commandes = commandes;

            if (!string.IsNullOrEmpty(commandeId))
            {
                var commande = await _commandeService.GetByIdAsync(commandeId);
                ViewBag.SelectedCommande = commande;
            }

            return View();
        }

        // POST: SupportTicket/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(SupportTicket ticket)
        {
            var userId = HttpContext.Session.GetString("UserId");
            var userName = HttpContext.Session.GetString("UserName");

            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            // Remove UserId and UserName from validation since they're set by the controller
            ModelState.Remove("UserId");
            ModelState.Remove("UserName");

            // Validate model state
            if (!ModelState.IsValid)
            {
                var commandes = await _commandeService.GetByUserIdAsync(userId);
                ViewBag.Commandes = commandes;
                
                if (!string.IsNullOrEmpty(ticket.CommandeId))
                {
                    var commande = await _commandeService.GetByIdAsync(ticket.CommandeId);
                    ViewBag.SelectedCommande = commande;
                }
                
                return View(ticket);
            }

            ticket.UserId = userId;
            ticket.UserName = userName;

            if (!string.IsNullOrEmpty(ticket.CommandeId))
            {
                var commande = await _commandeService.GetByIdAsync(ticket.CommandeId);
                ticket.NumeroCommande = commande?.NumeroCommande;
            }

            await _ticketService.CreateAsync(ticket);

            await _logService.CreateAsync(new Log
            {
                UserId = userId,
                UserName = HttpContext.Session.GetString("UserEmail"),
                Action = "CrÃ©ation ticket support",
                Description = $"Ticket crÃ©Ã©: {ticket.Sujet}",
                Entite = "SupportTicket",
                EntiteId = ticket.Id
            });

            TempData["Success"] = "Ticket crÃ©Ã© avec succÃ¨s!";
            return RedirectToAction("Index");
        }

        // GET: SupportTicket/Repondre/5 (Admin only)
        public async Task<IActionResult> Repondre(string id)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var ticket = await _ticketService.GetByIdAsync(id);
            if (ticket == null)
            {
                return NotFound();
            }

            return View(ticket);
        }

        // POST: SupportTicket/Repondre/5 (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Repondre(string id, string reponse)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            var ticket = await _ticketService.GetByIdAsync(id);
            if (ticket == null)
            {
                return NotFound();
            }

            await _ticketService.AddReponseAsync(id, reponse);

            await _logService.CreateAsync(new Log
            {
                UserId = HttpContext.Session.GetString("UserId"),
                UserName = HttpContext.Session.GetString("UserEmail"),
                Action = "RÃ©ponse ticket support",
                Description = $"RÃ©ponse au ticket: {ticket.Sujet}",
                Entite = "SupportTicket",
                EntiteId = id
            });

            TempData["Success"] = "RÃ©ponse envoyÃ©e!";
            return RedirectToAction("Index");
        }

        // POST: SupportTicket/Close/5 (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Close(string id)
        {
            if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole")))
            {
                return RedirectToAction("Login", "Users");
            }

            await _ticketService.UpdateStatutAsync(id, "Ferme");

            await _logService.CreateAsync(new Log
            {
                UserId = HttpContext.Session.GetString("UserId"),
                UserName = HttpContext.Session.GetString("UserEmail"),
                Action = "Fermeture ticket support",
                Description = $"Ticket fermÃ©: {id}",
                Entite = "SupportTicket",
                EntiteId = id
            });

            TempData["Success"] = "Ticket fermÃ©!";
            return RedirectToAction("Index");
        }
    }
}
