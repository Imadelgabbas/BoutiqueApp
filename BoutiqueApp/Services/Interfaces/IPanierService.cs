using BoutiqueApp.Models;

namespace BoutiqueApp.Services.Interfaces
{
    public interface IPanierService
    {
        Task<Panier?> GetByUserIdAsync(string userId);
        Task<Panier> GetOrCreateAsync(string userId);
        Task AddItemAsync(string userId, PanierItem item);
        Task UpdateItemQuantityAsync(string userId, string produitId, int quantite, string? taille = null, string? couleur = null);
        Task RemoveItemAsync(string userId, string produitId, string? taille = null, string? couleur = null);
        Task ClearAsync(string userId);
        Task<int> GetItemCountAsync(string userId);
    }
}
