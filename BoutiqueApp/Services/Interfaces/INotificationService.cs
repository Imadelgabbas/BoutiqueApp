using BoutiqueApp.Models;

namespace BoutiqueApp.Services.Interfaces
{
    public interface INotificationService
    {
        Task<List<Notification>> GetForUserAsync(string userId, bool includeRead = true);
        Task<List<Notification>> GetForAdminAsync(bool includeRead = true);
        Task<int> CountUnreadForUserAsync(string userId);
        Task<int> CountUnreadForAdminAsync();
        Task CreateForUserAsync(string userId, string titre, string message, Commande? commande = null);
        Task CreateForAdminAsync(string titre, string message, Commande? commande = null);
        Task CreateForUserOnceAsync(string userId, string eventKey, string titre, string message, Commande? commande = null);
        Task MarkAsReadAsync(string id, string? userId, bool isAdmin);
        Task MarkAllAsReadAsync(string? userId, bool isAdmin);
    }
}
