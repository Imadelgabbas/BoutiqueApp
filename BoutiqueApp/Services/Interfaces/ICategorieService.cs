using BoutiqueApp.Models;

namespace BoutiqueApp.Services.Interfaces
{
    public interface ICategorieService
    {
        Task<List<Categorie>> GetAllAsync();
        Task<Categorie?> GetByIdAsync(string id);
        Task<List<Categorie>> GetByParentIdAsync(string? parentId);
        Task<List<Categorie>> GetMainCategoriesAsync();
        Task<List<Categorie>> GetSubCategoriesAsync(string parentId);
        Task<Categorie> CreateAsync(Categorie categorie);
        Task UpdateAsync(string id, Categorie categorie);
        Task DeleteAsync(string id);
    }
}
