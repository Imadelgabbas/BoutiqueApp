using BoutiqueApp.Models;

namespace BoutiqueApp.Services.Interfaces
{
    public interface IProduitService
    {
        Task<List<Produit>> GetAllAsync();
        Task<Produit?> GetByIdAsync(string id);
        Task<List<Produit>> GetByCategorieAsync(string categorie);
        Task<List<Produit>> GetBySousCategorieAsync(string sousCategorie);
        Task<List<Produit>> GetPromotionsAsync();
        Task<List<Produit>> SearchAsync(string query);
        Task<Produit> CreateAsync(Produit produit);
        Task UpdateAsync(string id, Produit produit);
        Task DeleteAsync(string id);
        Task UpdateStockAsync(string id, int quantite);
        Task<bool> DecrementVariantStockAsync(string id, string? couleur, string? taille, int quantite);
        Task<bool> ReturnOrderStockAsync(string id, string? couleur, string? taille, int quantite, string operationId);
        Task<bool> IncrementVariantStockAsync(string id, string? couleur, string? taille, int quantite);
    }
}
