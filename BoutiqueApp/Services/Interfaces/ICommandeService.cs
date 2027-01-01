using BoutiqueApp.Models;

namespace BoutiqueApp.Services.Interfaces
{
    public interface ICommandeService
    {
        Task<List<Commande>> GetAllAsync();
        Task<Commande?> GetByIdAsync(string id);
        Task<List<Commande>> GetByUserIdAsync(string userId);
        Task<List<Commande>> GetByLivreurIdAsync(string livreurId);
        Task<List<Commande>> GetByStatutAsync(string statut);
        Task<Commande> CreateAsync(Commande commande);
        Task UpdateNotesAsync(string id, string? notes);
        Task<bool> TryUpdateDeliveryPriceAsync(string id, decimal price);
        Task UpdateStatutAsync(string id, string statut);
        Task<bool> TryUpdateStatutAsync(string id, string expectedStatut, string statut);
        Task<bool> AssignLivreurAsync(Commande commande, string livreurId, string livreurNom);
        Task DeleteAsync(string id);
        Task<string> GenerateNumeroCommandeAsync();
    }
}
