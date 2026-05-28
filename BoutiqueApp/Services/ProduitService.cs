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
            var produits = await _context.Produits.Find(_ => true).ToListAsync();
            produits.ForEach(produit => NormalizeLoadedProduct(produit));
            return produits;
        }

        public async Task<Produit?> GetByIdAsync(string id)
        {
            var produit = await _context.Produits.Find(p => p.Id == id).FirstOrDefaultAsync();
            return NormalizeLoadedProduct(produit);
        }

        public async Task<List<Produit>> GetByCategorieAsync(string categorie)
        {
            var produits = await _context.Produits.Find(p => p.Categorie == categorie && p.Actif).ToListAsync();
            produits.ForEach(produit => NormalizeLoadedProduct(produit));
            return produits;
        }

        public async Task<List<Produit>> GetBySousCategorieAsync(string sousCategorie)
        {
            var produits = await _context.Produits.Find(p => p.SousCategorie == sousCategorie && p.Actif).ToListAsync();
            produits.ForEach(produit => NormalizeLoadedProduct(produit));
            return produits;
        }

        public async Task<List<Produit>> GetPromotionsAsync()
        {
            var produits = await _context.Produits.Find(p => p.EnPromotion && p.Actif).ToListAsync();
            produits.ForEach(produit => NormalizeLoadedProduct(produit));
            return produits;
        }

        public async Task<List<Produit>> SearchAsync(string query)
        {
            var filter = Builders<Produit>.Filter.Or(
                Builders<Produit>.Filter.Regex(p => p.Nom, new MongoDB.Bson.BsonRegularExpression(query, "i")),
                Builders<Produit>.Filter.Regex(p => p.Description, new MongoDB.Bson.BsonRegularExpression(query, "i")),
                Builders<Produit>.Filter.Regex(p => p.Marque, new MongoDB.Bson.BsonRegularExpression(query, "i"))
            );
            var produits = await _context.Produits.Find(filter).ToListAsync();
            produits.ForEach(produit => NormalizeLoadedProduct(produit));
            return produits;
        }

        public async Task<Produit> CreateAsync(Produit produit)
        {
            NormalizeProductBrand(produit);
            produit.NormalizeInventoryData();
            await _context.Produits.InsertOneAsync(produit);
            return produit;
        }

        public async Task UpdateAsync(string id, Produit produit)
        {
            produit.Id = id;
            NormalizeProductBrand(produit);
            produit.NormalizeInventoryData();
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

        public async Task<bool> DecrementVariantStockAsync(string id, string? couleur, string? taille, int quantite)
        {
            var produit = await GetByIdAsync(id);
            if (produit == null)
            {
                return false;
            }

            if (!produit.DecrementStockForVariant(couleur, taille, quantite))
            {
                return false;
            }

            await UpdateAsync(id, produit);
            return true;
        }

        public async Task<bool> IncrementVariantStockAsync(string id, string? couleur, string? taille, int quantite)
        {
            var produit = await GetByIdAsync(id);
            if (produit == null)
            {
                return false;
            }

            if (!produit.IncrementStockForVariant(couleur, taille, quantite))
            {
                return false;
            }

            await UpdateAsync(id, produit);
            return true;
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

        private static Produit? NormalizeLoadedProduct(Produit? produit)
        {
            if (produit == null)
            {
                return null;
            }

            produit.NormalizeInventoryData();
            return produit;
        }
    }
}
