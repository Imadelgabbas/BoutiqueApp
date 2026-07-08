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
        Task UpdateAsync(string id, Commande commande);
        Task UpdateStatutAsync(string id, string statut);
        Task<bool> TryUpdateStatutAsync(string id, string expectedStatut, string statut);
        Task AssignLivreurAsync(string commandeId, string livreurId, string livreurNom);
        Task<bool> StartLivreurDeliveryAsync(string commandeId, string livreurId);
        Task<bool> MarkLivreurDeliveredAsync(string commandeId, string livreurId, bool paiementEncaisse);
        Task<bool> MarkLivreurFailedAsync(string commandeId, string livreurId, string noteLivraison);
        Task UpdateStatutPaiementAsync(string id, string statutPaiement);
        Task DeleteAsync(string id);
        Task<string> GenerateNumeroCommandeAsync();
    }
}
