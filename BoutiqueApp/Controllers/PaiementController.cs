using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;

namespace BoutiqueApp.Controllers;

public class PaiementController(ICommandeService commandes, IPaiementService paiements, ICashDeliveryService delivery) : Controller
{
    public async Task<IActionResult> Index()
    {
        var userId = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrWhiteSpace(userId)) return RedirectToAction("Login", "Users");
        ViewBag.IsAdmin = false;
        return View("Suivi", await commandes.GetByUserIdAsync(userId));
    }
    public async Task<IActionResult> All()
    {
        if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole"))) return Forbid();
        ViewBag.IsAdmin = true;
        return View("Suivi", await commandes.GetAllAsync());
    }
    public Task<IActionResult> PendingSurPlace() => All();
    public async Task<IActionResult> Details(string id)
    {
        var userId = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrWhiteSpace(userId)) return RedirectToAction("Login", "Users");
        if (!ObjectId.TryParse(id, out _)) return NotFound();
        var payment = await paiements.GetByIdAsync(id);
        if (payment == null) return NotFound();
        if (payment.UserId != userId && !RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole"))) return Forbid();
        ViewBag.Commande = await commandes.GetByIdAsync(payment.CommandeId);
        return View(payment);
    }
    [HttpGet]
    public IActionResult PayOnline() => NotFound();
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ProcessOnlinePayment() => NotFound();
    // Compatibility endpoint: read-only, never creates a payment.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> PaySurPlace(string commandeId)
    {
        var userId = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrWhiteSpace(userId)) return RedirectToAction("Login", "Users");
        if (!ObjectId.TryParse(commandeId, out _)) return NotFound();
        var order = await commandes.GetByIdAsync(commandeId);
        if (order == null) return NotFound();
        if (order.UserId != userId) return Forbid();
        TempData["Success"] = "Le règlement s’effectue uniquement à la livraison.";
        return RedirectToAction("Details", "Commandes", new { id = commandeId });
    }
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ConfirmSurPlace() => NotFound();
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Collect(string id, string? motif)
    {
        if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole"))) return Forbid();
        if (string.IsNullOrWhiteSpace(motif))
        {
            TempData["Error"] = "Indiquez le motif de cet encaissement administratif exceptionnel.";
            return RedirectToAction("PendingSurPlace");
        }
        return await Execute(id, "collect", motif.Trim());
    }
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Remit(string id) => Execute(id, "remit");
    private async Task<IActionResult> Execute(string id, string action, string? note = null)
    {
        if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole"))) return Forbid();
        var result = await delivery.ExecuteAsync(id, HttpContext.Session.GetString("UserId") ?? "", action, note);
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return RedirectToAction("PendingSurPlace");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmReturn(string id, bool articlesRecus)
    {
        if (!RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole"))) return Forbid();
        if (!articlesRecus) TempData["Error"] = "Confirmez d’abord la réception physique des articles.";
        else
        {
            var result = await delivery.ExecuteAsync(id, HttpContext.Session.GetString("UserId") ?? "", "return");
            TempData[result.Success ? "Success" : "Error"] = result.Message;
        }
        return RedirectToAction("Details", "Commandes", new { id });
    }
}
