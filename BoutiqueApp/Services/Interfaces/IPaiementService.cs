using BoutiqueApp.Models;

namespace BoutiqueApp.Services.Interfaces
{
    public interface IPaiementService
    {
        Task<List<Paiement>> GetAllAsync();
        Task<Paiement?> GetByIdAsync(string id);
        Task<Paiement?> GetByCommandeIdAsync(string commandeId);
        Task<List<Paiement>> GetByUserIdAsync(string userId);
        Task<List<Paiement>> GetByStatutAsync(string statut);
        Task<Paiement> CreateAsync(Paiement paiement);
        Task UpdateAsync(string id, Paiement paiement);
        Task UpdateStatutAsync(string id, string statut);
        Task DeleteAsync(string id);
    }
}
