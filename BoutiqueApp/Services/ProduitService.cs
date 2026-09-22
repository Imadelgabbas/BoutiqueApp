using MongoDB.Driver;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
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
            var document = produit.ToBsonDocument();
            document.Remove("_id");
            document.Remove("stockOperations");
            await _context.Produits.UpdateOneAsync(p => p.Id == id, new BsonDocument("$set", document));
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

        public Task<bool> DecrementVariantStockAsync(string id, string? couleur, string? taille, int quantite)
            => ChangeStockAsync(id, couleur, taille, quantite, false, null);

        public Task<bool> IncrementVariantStockAsync(string id, string? couleur, string? taille, int quantite)
            => ChangeStockAsync(id, couleur, taille, quantite, true, null);

        public Task<bool> ReturnOrderStockAsync(string id, string? couleur, string? taille, int quantite, string operationId)
            => ChangeStockAsync(id, couleur, taille, quantite, true, operationId);

        private async Task<bool> ChangeStockAsync(string id, string? couleur, string? taille, int quantite, bool increment, string? operationId)
        {
            if (!ObjectId.TryParse(id, out var objectId) || quantite <= 0) return false;
            var collection = _context.Produits.Database.GetCollection<BsonDocument>("Produits");
            for (var attempt = 0; attempt < 8; attempt++)
            {
                var original = await collection.Find(new BsonDocument("_id", objectId)).FirstOrDefaultAsync();
                if (original == null) return false;
                var product = BsonSerializer.Deserialize<Produit>(original);
                if (operationId != null && product.StockOperations.Contains(operationId)) return true;
                if (!increment && !product.Actif) return false;
                var changed = increment ? product.IncrementStockForVariant(couleur, taille, quantite)
                    : product.DecrementStockForVariant(couleur, taille, quantite);
                if (!changed) return false;
                var after = product.ToBsonDocument();
                var filter = new BsonDocument("_id", objectId);
                var fields = new[] { "stock", "stockParTaille", "variantes", "tailles", "couleurs", "actif", "stockOperations" };
                foreach (var field in fields)
                    filter[field] = original.TryGetValue(field, out var value) ? value : new BsonDocument("$exists", false);
                var values = new BsonDocument();
                foreach (var field in fields.Take(5)) values[field] = after[field];
                var update = new BsonDocument("$set", values);
                if (operationId != null) update["$addToSet"] = new BsonDocument("stockOperations", operationId);
                var result = await collection.UpdateOneAsync(filter, update);
                if (result.ModifiedCount == 1) return true;
            }
            return false;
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
