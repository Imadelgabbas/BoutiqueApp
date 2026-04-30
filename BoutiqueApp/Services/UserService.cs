using MongoDB.Driver;
using BoutiqueApp.Data;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;
using MongoDB.Bson;
using System.Text.RegularExpressions;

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
            if (string.IsNullOrWhiteSpace(email))
            {
                return null;
            }

            return await _context.Users.Find(u => u.Email == email).FirstOrDefaultAsync();
        }

        public async Task<User?> GetByEmailCaseInsensitiveAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return null;
            }

            var normalizedEmail = email.Trim();
            var filter = Builders<User>.Filter.Regex(
                u => u.Email,
                new BsonRegularExpression($"^{Regex.Escape(normalizedEmail)}$", "i"));

            return await _context.Users.Find(filter).FirstOrDefaultAsync();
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

                if (string.IsNullOrEmpty(user.MotDePasse) || user.MotDePasse.StartsWith("$2"))
                {
                    user.MotDePasse = existingUser.MotDePasse;
                }
                else
                {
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
            var (user, _) = await AuthenticateAsyncWithReason(email, password);
            return user;
        }

        public async Task<(User? user, string? reason)> AuthenticateAsyncWithReason(string email, string password)
        {
            var user = await GetByEmailCaseInsensitiveAsync(email);
            if (user == null)
            {
                return (null, "invalid_credentials");
            }

            var nowUtc = DateTime.UtcNow;
            if (user.LockoutEndUtc.HasValue)
            {
                if (user.LockoutEndUtc.Value > nowUtc)
                {
                    return (null, "account_locked");
                }

                user.LockoutEndUtc = null;
                user.FailedLoginAttempts = 0;
                await UpdateAsync(user.Id!, user);
            }

            if (!BCrypt.Net.BCrypt.Verify(password, user.MotDePasse))
            {
                user.FailedLoginAttempts += 1;

                if (user.FailedLoginAttempts >= SecurityRules.LockoutMaxAttempts)
                {
                    user.FailedLoginAttempts = 0;
                    user.LockoutEndUtc = nowUtc.AddMinutes(SecurityRules.LockoutDurationMinutes);
                    await UpdateAsync(user.Id!, user);
                    return (null, "account_locked");
                }

                await UpdateAsync(user.Id!, user);
                return (null, "invalid_credentials");
            }

            if (user.FailedLoginAttempts > 0 || user.LockoutEndUtc != null)
            {
                user.FailedLoginAttempts = 0;
                user.LockoutEndUtc = null;
                await UpdateAsync(user.Id!, user);
            }

            if (!user.Actif)
            {
                return (null, "account_inactive");
            }

            if (!user.IsEmailVerified)
            {
                return (null, "email_not_verified");
            }

            return (user, null);
        }

        public async Task<List<User>> GetClientsByRoleAsync(string role)
        {
            return await _context.Users.Find(u => u.Role == role).ToListAsync();
        }
    }
}
