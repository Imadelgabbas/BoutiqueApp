using MongoDB.Driver;
using BoutiqueApp.Data;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;

namespace BoutiqueApp.Services
{
    public class CategorieService : ICategorieService
    {
        private readonly MongoDbContext _context;

        public CategorieService(MongoDbContext context)
        {
            _context = context;
        }

        public async Task<List<Categorie>> GetAllAsync()
        {
            return await _context.Categories.Find(_ => true).SortBy(c => c.Ordre).ToListAsync();
        }

        public async Task<Categorie?> GetByIdAsync(string id)
        {
            return await _context.Categories.Find(c => c.Id == id).FirstOrDefaultAsync();
        }

        public async Task<List<Categorie>> GetByParentIdAsync(string? parentId)
        {
            if (parentId == null)
            {
                return await _context.Categories.Find(c => c.ParentId == null).SortBy(c => c.Ordre).ToListAsync();
            }
            return await _context.Categories.Find(c => c.ParentId == parentId).SortBy(c => c.Ordre).ToListAsync();
        }

        public async Task<List<Categorie>> GetMainCategoriesAsync()
        {
            return await _context.Categories.Find(c => c.ParentId == null && c.Actif).SortBy(c => c.Ordre).ToListAsync();
        }

        public async Task<List<Categorie>> GetSubCategoriesAsync(string parentId)
        {
            return await _context.Categories.Find(c => c.ParentId == parentId && c.Actif).SortBy(c => c.Ordre).ToListAsync();
        }

        public async Task<Categorie> CreateAsync(Categorie categorie)
        {
            await _context.Categories.InsertOneAsync(categorie);
            return categorie;
        }

        public async Task UpdateAsync(string id, Categorie categorie)
        {
            categorie.Id = id;
            await _context.Categories.ReplaceOneAsync(c => c.Id == id, categorie);
        }

        public async Task DeleteAsync(string id)
        {
            await _context.Categories.DeleteOneAsync(c => c.Id == id);
        }
    }
}
