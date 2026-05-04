using BoutiqueApp.Models;

namespace BoutiqueApp.Services.Interfaces
{
    public interface IWishlistService
    {
        Task<Wishlist?> GetWishlistByUserId(string userId);
        Task<bool> AddProduct(string userId, string productId);
        Task<bool> RemoveProduct(string userId, string productId);
        Task<bool> IsInWishlist(string userId, string productId);
        Task<List<Produit>> GetWishlistProducts(string userId);
        Task<int> Count(string userId);
    }
}
