using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;

namespace BoutiqueApp.Controllers;

public class LivreurController(ICommandeService commandes, ICashDeliveryService delivery) : Controller
{
    public async Task<IActionResult> Index()
    {
        var id = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrWhiteSpace(id)) return RedirectToAction("Login", "Users");
        if (!RolePermissions.IsLivreur(HttpContext.Session.GetString("UserRole"))) return Forbid();
        return View("Index", await commandes.GetByLivreurIdAsync(id));
    }
    public Task<IActionResult> Dashboard() => Index();

    public async Task<IActionResult> Details(string id)
    {
        var userId = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrWhiteSpace(userId)) return RedirectToAction("Login", "Users");
        if (!RolePermissions.IsLivreur(HttpContext.Session.GetString("UserRole"))) return Forbid();

        var commande = await commandes.GetByIdAsync(id);
        if (commande == null) return NotFound();
        if (!string.Equals(commande.LivreurId, userId, StringComparison.Ordinal)) return Forbid();

        return View(commande);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> StartDelivery(string id) => Execute(id, "start");
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> MarkDelivered(string id) => Execute(id, "deliver");
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> CollectPayment(string id) => Execute(id, "collect");
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> MarkFailed(string id, string noteLivraison) => Execute(id, "fail", noteLivraison);
    private async Task<IActionResult> Execute(string id, string action, string? note = null)
    {
        if (!RolePermissions.IsLivreur(HttpContext.Session.GetString("UserRole"))) return Forbid();
        var result = await delivery.ExecuteAsync(id, HttpContext.Session.GetString("UserId") ?? "", action, note);
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return RedirectToAction("Index");
    }
}
