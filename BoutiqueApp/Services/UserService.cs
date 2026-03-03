using MongoDB.Driver;
using BoutiqueApp.Data;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;

namespace BoutiqueApp.Services
{
    public class UserService : IUserService
    {
        private readonly MongoDbContext _context;

        public UserService(MongoDbContext context)
        {
            _context = context;
        }

        public async Task<List<User>> GetAllAsync()
        {
            return await _context.Users.Find(_ => true).ToListAsync();
        }

        public async Task<User?> GetByIdAsync(string id)
        {
            return await _context.Users.Find(u => u.Id == id).FirstOrDefaultAsync();
        }

        public async Task<User?> GetByEmailAsync(string email)
        {
            return await _context.Users.Find(u => u.Email == email).FirstOrDefaultAsync();
        }

        public async Task<User> CreateAsync(User user)
        {
            user.MotDePasse = BCrypt.Net.BCrypt.HashPassword(user.MotDePasse);
            await _context.Users.InsertOneAsync(user);
            return user;
        }

        public async Task UpdateAsync(string id, User user)
        {
            var existingUser = await GetByIdAsync(id);
            if (existingUser != null)
            {
                user.Id = id;
                
                // Preserve password: only hash if it's a new plain-text password (doesn't start with BCrypt prefix)
                if (string.IsNullOrEmpty(user.MotDePasse) || user.MotDePasse.StartsWith("$2"))
                {
                    // Password is empty or already hashed - preserve the existing one
                    user.MotDePasse = existingUser.MotDePasse;
                }
                else
                {
                    // It's a new plain-text password - hash it
                    user.MotDePasse = BCrypt.Net.BCrypt.HashPassword(user.MotDePasse);
                }
                
                await _context.Users.ReplaceOneAsync(u => u.Id == id, user);
            }
        }

        public async Task DeleteAsync(string id)
        {
            await _context.Users.DeleteOneAsync(u => u.Id == id);
        }

        public async Task<User?> AuthenticateAsync(string email, string password)
        {
            var user = await GetByEmailAsync(email);
            if (user != null && BCrypt.Net.BCrypt.Verify(password, user.MotDePasse))
            {
                if (!user.Actif) return null;  // ← AJOUTEZ CETTE LIGNE
                return user;
            }
            return null;
        }

        // New method to authenticate with detailed status
        public async Task<(User? user, string? reason)> AuthenticateAsyncWithReason(string email, string password)
        {
            var user = await GetByEmailAsync(email);
            if (user == null)
            {
                return (null, "invalid_credentials");
            }

            if (!BCrypt.Net.BCrypt.Verify(password, user.MotDePasse))
            {
                return (null, "invalid_credentials");
            }

            if (!user.Actif)
            {
                return (null, "account_inactive");
            }

            return (user, null);
        }



        public async Task<List<User>> GetClientsByRoleAsync(string role)
        {
            return await _context.Users.Find(u => u.Role == role).ToListAsync();
        }
    }
}
