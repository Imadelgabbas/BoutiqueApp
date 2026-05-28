using MongoDB.Driver;
using BoutiqueApp.Data;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;

namespace BoutiqueApp.Services
{
    public class PanierService : IPanierService
    {
        private readonly MongoDbContext _context;

        public PanierService(MongoDbContext context)
        {
            _context = context;
        }

        public async Task<Panier?> GetByUserIdAsync(string userId)
        {
            return await _context.Paniers.Find(p => p.UserId == userId).FirstOrDefaultAsync();
        }

        public async Task<Panier> GetOrCreateAsync(string userId)
        {
            var panier = await GetByUserIdAsync(userId);
            if (panier == null)
            {
                panier = new Panier { UserId = userId };
                await _context.Paniers.InsertOneAsync(panier);
            }
            return panier;
        }

        public async Task AddItemAsync(string userId, PanierItem item)
        {
            var panier = await GetOrCreateAsync(userId);
            var existingItem = panier.Items.FirstOrDefault(i => 
                i.ProduitId == item.ProduitId && 
                i.Taille == item.Taille && 
                i.Couleur == item.Couleur);

            if (existingItem != null)
            {
                existingItem.Quantite += item.Quantite;
            }
            else
            {
                panier.Items.Add(item);
            }

            panier.DateModification = DateTime.Now;
            await _context.Paniers.ReplaceOneAsync(p => p.Id == panier.Id, panier);
        }

        public async Task UpdateItemQuantityAsync(string userId, string produitId, int quantite, string? taille = null, string? couleur = null)
        {
            var panier = await GetByUserIdAsync(userId);
            if (panier != null)
            {
                var matchExactVariant = !string.IsNullOrWhiteSpace(taille) || !string.IsNullOrWhiteSpace(couleur);
                var item = matchExactVariant
                    ? panier.Items.FirstOrDefault(i =>
                        i.ProduitId == produitId
                        && string.Equals(i.Taille ?? string.Empty, taille ?? string.Empty, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(i.Couleur ?? string.Empty, couleur ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                    : panier.Items.FirstOrDefault(i => i.ProduitId == produitId);
                if (item != null)
                {
                    if (quantite <= 0)
                    {
                        panier.Items.Remove(item);
                    }
                    else
                    {
                        item.Quantite = quantite;
                    }
                    panier.DateModification = DateTime.Now;
                    await _context.Paniers.ReplaceOneAsync(p => p.Id == panier.Id, panier);
                }
            }
        }

        public async Task RemoveItemAsync(string userId, string produitId, string? taille = null, string? couleur = null)
        {
            var panier = await GetByUserIdAsync(userId);
            if (panier != null)
            {
                var matchExactVariant = !string.IsNullOrWhiteSpace(taille) || !string.IsNullOrWhiteSpace(couleur);
                panier.Items.RemoveAll(i =>
                    i.ProduitId == produitId
                    && (!matchExactVariant
                        || (string.Equals(i.Taille ?? string.Empty, taille ?? string.Empty, StringComparison.OrdinalIgnoreCase)
                            && string.Equals(i.Couleur ?? string.Empty, couleur ?? string.Empty, StringComparison.OrdinalIgnoreCase))));
                panier.DateModification = DateTime.Now;
                await _context.Paniers.ReplaceOneAsync(p => p.Id == panier.Id, panier);
            }
        }

        public async Task ClearAsync(string userId)
        {
            var panier = await GetByUserIdAsync(userId);
            if (panier != null)
            {
                panier.Items.Clear();
                panier.DateModification = DateTime.Now;
                await _context.Paniers.ReplaceOneAsync(p => p.Id == panier.Id, panier);
            }
        }

        public async Task<int> GetItemCountAsync(string userId)
        {
            var panier = await GetByUserIdAsync(userId);
            return panier?.Items.Sum(i => i.Quantite) ?? 0;
        }
    }
}
