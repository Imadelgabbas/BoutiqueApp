using BoutiqueApp.Models;

namespace BoutiqueApp.Services.Interfaces
{
    public interface IUserService
    {
        Task<List<User>> GetAllAsync();
        Task<User?> GetByIdAsync(string id);
        Task<User?> GetByEmailAsync(string email);
        Task<User?> GetByEmailCaseInsensitiveAsync(string email);
        Task<User> CreateAsync(User user);
        Task UpdateAsync(string id, User user);
        Task DeleteAsync(string id);
        Task<User?> AuthenticateAsync(string email, string password);
        Task<(User? user, string? reason)> AuthenticateAsyncWithReason(string email, string password);
        Task<List<User>> GetClientsByRoleAsync(string role);
    }
}
