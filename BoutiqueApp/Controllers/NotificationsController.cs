using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;
using Microsoft.AspNetCore.Mvc;

namespace BoutiqueApp.Controllers
{
    public class NotificationsController : Controller
    {
        private readonly INotificationService _notificationService;

        public NotificationsController(INotificationService notificationService)
        {
            _notificationService = notificationService;
        }

        // GET: Notifications
        public async Task<IActionResult> Index()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrWhiteSpace(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            var isAdmin = RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole"));
            var notifications = isAdmin
                ? await _notificationService.GetForAdminAsync()
                : await _notificationService.GetForUserAsync(userId);

            ViewBag.IsAdminNotifications = isAdmin;
            return View(notifications);
        }

        // POST: Notifications/MarkAsRead/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAsRead(string id)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrWhiteSpace(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            var isAdmin = RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole"));
            await _notificationService.MarkAsReadAsync(id, userId, isAdmin);

            return RedirectToAction("Index");
        }

        // POST: Notifications/MarkAllAsRead
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllAsRead()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrWhiteSpace(userId))
            {
                return RedirectToAction("Login", "Users");
            }

            var isAdmin = RolePermissions.CanAccessAdmin(HttpContext.Session.GetString("UserRole"));
            await _notificationService.MarkAllAsReadAsync(userId, isAdmin);

            return RedirectToAction("Index");
        }
    }
}
