using BoutiqueApp.Models;

namespace BoutiqueApp.Services.Interfaces
{
    public interface ICommandeService
    {
        Task<List<Commande>> GetAllAsync();
        Task<Commande?> GetByIdAsync(string id);
        Task<List<Commande>> GetByUserIdAsync(string userId);
        Task<List<Commande>> GetByStatutAsync(string statut);
        Task<Commande> CreateAsync(Commande commande);
        Task UpdateAsync(string id, Commande commande);
        Task UpdateStatutAsync(string id, string statut);
        Task<bool> TryUpdateStatutAsync(string id, string expectedStatut, string statut);
        Task UpdateStatutPaiementAsync(string id, string statutPaiement);
        Task DeleteAsync(string id);
        Task<string> GenerateNumeroCommandeAsync();
    }
}
