using BoutiqueApp.Data;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;
using MongoDB.Driver;

namespace BoutiqueApp.Services
{
    public class WishlistService : IWishlistService
    {
        private readonly MongoDbContext _context;

        public WishlistService(MongoDbContext context)
        {
            _context = context;
        }

        public async Task<Wishlist?> GetWishlistByUserId(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return null;
            }

            return await _context.Wishlists.Find(wishlist => wishlist.UserId == userId).FirstOrDefaultAsync();
        }

        public async Task<bool> AddProduct(string userId, string productId)
        {
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(productId))
            {
                return false;
            }

            var productExists = await _context.Produits.Find(product => product.Id == productId && product.Actif).AnyAsync();
            if (!productExists)
            {
                return false;
            }

            var wishlist = await GetOrCreateWishlist(userId);
            if (wishlist.Items.Any(item => string.Equals(item.ProductId, productId, StringComparison.Ordinal)))
            {
                return true;
            }

            wishlist.Items.Add(new WishlistItem
            {
                ProductId = productId,
                DateAjout = DateTime.Now
            });

            wishlist.DateModification = DateTime.Now;
            await _context.Wishlists.ReplaceOneAsync(existing => existing.Id == wishlist.Id, wishlist);

            return true;
        }

        public async Task<bool> RemoveProduct(string userId, string productId)
        {
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(productId))
            {
                return false;
            }

            var wishlist = await GetWishlistByUserId(userId);
            if (wishlist == null)
            {
                return false;
            }

            var removedCount = wishlist.Items.RemoveAll(item => string.Equals(item.ProductId, productId, StringComparison.Ordinal));
            if (removedCount == 0)
            {
                return false;
            }

            wishlist.DateModification = DateTime.Now;
            await _context.Wishlists.ReplaceOneAsync(existing => existing.Id == wishlist.Id, wishlist);

            return true;
        }

        public async Task<bool> IsInWishlist(string userId, string productId)
        {
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(productId))
            {
                return false;
            }

            var wishlist = await GetWishlistByUserId(userId);
            return wishlist?.Items.Any(item => string.Equals(item.ProductId, productId, StringComparison.Ordinal)) == true;
        }

        public async Task<List<Produit>> GetWishlistProducts(string userId)
        {
            var wishlist = await GetWishlistByUserId(userId);
            if (wishlist == null || wishlist.Items.Count == 0)
            {
                return new List<Produit>();
            }

            var normalizedItems = wishlist.Items
                .Where(item => !string.IsNullOrWhiteSpace(item.ProductId))
                .GroupBy(item => item.ProductId, StringComparer.Ordinal)
                .Select(group => group
                    .OrderByDescending(item => item.DateAjout)
                    .First())
                .OrderByDescending(item => item.DateAjout)
                .ToList();

            var productIds = normalizedItems
                .Select(item => item.ProductId)
                .ToList();

            if (productIds.Count == 0)
            {
                return new List<Produit>();
            }

            var products = await _context.Produits
                .Find(product => productIds.Contains(product.Id!) && product.Actif)
                .ToListAsync();

            var productsById = products
                .Where(product => !string.IsNullOrWhiteSpace(product.Id))
                .ToDictionary(product => product.Id!, StringComparer.Ordinal);

            var orderedProducts = new List<Produit>();
            var cleanedItems = new List<WishlistItem>();

            foreach (var item in normalizedItems)
            {
                if (productsById.TryGetValue(item.ProductId, out var product))
                {
                    orderedProducts.Add(product);
                    cleanedItems.Add(item);
                }
            }

            if (cleanedItems.Count != wishlist.Items.Count || normalizedItems.Count != wishlist.Items.Count)
            {
                wishlist.Items = cleanedItems;
                wishlist.DateModification = DateTime.Now;
                await _context.Wishlists.ReplaceOneAsync(existing => existing.Id == wishlist.Id, wishlist);
            }

            return orderedProducts;
        }

        public async Task<int> Count(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return 0;
            }

            var products = await GetWishlistProducts(userId);
            return products.Count;
        }

        private async Task<Wishlist> GetOrCreateWishlist(string userId)
        {
            var wishlist = await GetWishlistByUserId(userId);
            if (wishlist != null)
            {
                return wishlist;
            }

            wishlist = new Wishlist
            {
                UserId = userId,
                DateCreation = DateTime.Now,
                DateModification = DateTime.Now
            };

            await _context.Wishlists.InsertOneAsync(wishlist);
            return wishlist;
        }
    }
}
