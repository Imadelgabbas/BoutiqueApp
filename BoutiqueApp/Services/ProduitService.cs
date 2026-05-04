using MongoDB.Driver;
using BoutiqueApp.Data;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;

namespace BoutiqueApp.Services
{
    public class ProduitService : IProduitService
    {
        private const string DefaultBrand = "Maison Cuir";
        private readonly MongoDbContext _context;

        public ProduitService(MongoDbContext context)
        {
            _context = context;
        }

        public async Task<List<Produit>> GetAllAsync()
        {
            return await _context.Produits.Find(_ => true).ToListAsync();
        }

        public async Task<Produit?> GetByIdAsync(string id)
        {
            return await _context.Produits.Find(p => p.Id == id).FirstOrDefaultAsync();
        }

        public async Task<List<Produit>> GetByCategorieAsync(string categorie)
        {
            return await _context.Produits.Find(p => p.Categorie == categorie && p.Actif).ToListAsync();
        }

        public async Task<List<Produit>> GetBySousCategorieAsync(string sousCategorie)
        {
            return await _context.Produits.Find(p => p.SousCategorie == sousCategorie && p.Actif).ToListAsync();
        }

        public async Task<List<Produit>> GetPromotionsAsync()
        {
            return await _context.Produits.Find(p => p.EnPromotion && p.Actif).ToListAsync();
        }

        public async Task<List<Produit>> SearchAsync(string query)
        {
            var filter = Builders<Produit>.Filter.Or(
                Builders<Produit>.Filter.Regex(p => p.Nom, new MongoDB.Bson.BsonRegularExpression(query, "i")),
                Builders<Produit>.Filter.Regex(p => p.Description, new MongoDB.Bson.BsonRegularExpression(query, "i")),
                Builders<Produit>.Filter.Regex(p => p.Marque, new MongoDB.Bson.BsonRegularExpression(query, "i"))
            );
            return await _context.Produits.Find(filter).ToListAsync();
        }

        public async Task<Produit> CreateAsync(Produit produit)
        {
            NormalizeProductBrand(produit);
            await _context.Produits.InsertOneAsync(produit);
            return produit;
        }

        public async Task UpdateAsync(string id, Produit produit)
        {
            produit.Id = id;
            NormalizeProductBrand(produit);
            await _context.Produits.ReplaceOneAsync(p => p.Id == id, produit);
        }

        public async Task DeleteAsync(string id)
        {
            await _context.Produits.DeleteOneAsync(p => p.Id == id);
        }

        public async Task UpdateStockAsync(string id, int quantite)
        {
            var update = Builders<Produit>.Update.Inc(p => p.Stock, quantite);
            await _context.Produits.UpdateOneAsync(p => p.Id == id, update);
        }

        private static void NormalizeProductBrand(Produit produit)
        {
            if (produit == null)
            {
                return;
            }

            produit.Marque = string.IsNullOrWhiteSpace(produit.Marque)
                ? DefaultBrand
                : produit.Marque.Trim();
        }
    }
}
