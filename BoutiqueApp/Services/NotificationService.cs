using BoutiqueApp.Data;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;
using MongoDB.Driver;

namespace BoutiqueApp.Services
{
    public class NotificationService : INotificationService
    {
        private readonly MongoDbContext _context;

        public NotificationService(MongoDbContext context)
        {
            _context = context;
        }

        public async Task<List<Notification>> GetForUserAsync(string userId, bool includeRead = true)
        {
            var filter = Builders<Notification>.Filter.Eq(n => n.RecipientType, Notification.RecipientTypeUser)
                & Builders<Notification>.Filter.Eq(n => n.RecipientUserId, userId);

            if (!includeRead)
            {
                filter &= Builders<Notification>.Filter.Eq(n => n.Lu, false);
            }

            return await _context.Notifications
                .Find(filter)
                .SortByDescending(n => n.DateCreation)
                .ToListAsync();
        }

        public async Task<List<Notification>> GetForAdminAsync(bool includeRead = true)
        {
            var filter = Builders<Notification>.Filter.Eq(n => n.RecipientType, Notification.RecipientTypeAdmin);

            if (!includeRead)
            {
                filter &= Builders<Notification>.Filter.Eq(n => n.Lu, false);
            }

            return await _context.Notifications
                .Find(filter)
                .SortByDescending(n => n.DateCreation)
                .ToListAsync();
        }

        public async Task<int> CountUnreadForUserAsync(string userId)
        {
            var filter = Builders<Notification>.Filter.Eq(n => n.RecipientType, Notification.RecipientTypeUser)
                & Builders<Notification>.Filter.Eq(n => n.RecipientUserId, userId)
                & Builders<Notification>.Filter.Eq(n => n.Lu, false);

            return (int)await _context.Notifications.CountDocumentsAsync(filter);
        }

        public async Task<int> CountUnreadForAdminAsync()
        {
            var filter = Builders<Notification>.Filter.Eq(n => n.RecipientType, Notification.RecipientTypeAdmin)
                & Builders<Notification>.Filter.Eq(n => n.Lu, false);

            return (int)await _context.Notifications.CountDocumentsAsync(filter);
        }

        public async Task CreateForUserAsync(string userId, string titre, string message, Commande? commande = null)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return;
            }

            await CreateAsync(new Notification
            {
                RecipientType = Notification.RecipientTypeUser,
                RecipientUserId = userId,
                Titre = titre,
                Message = message,
                CommandeId = commande?.Id,
                NumeroCommande = commande?.NumeroCommande
            });
        }

        public async Task CreateForAdminAsync(string titre, string message, Commande? commande = null)
        {
            await CreateAsync(new Notification
            {
                RecipientType = Notification.RecipientTypeAdmin,
                Titre = titre,
                Message = message,
                CommandeId = commande?.Id,
                NumeroCommande = commande?.NumeroCommande
            });
        }

        public async Task CreateForUserOnceAsync(
            string userId,
            string eventKey,
            string titre,
            string message,
            Commande? commande = null)
        {
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(eventKey))
            {
                return;
            }

            var filter = Builders<Notification>.Filter.Eq(n => n.RecipientType, Notification.RecipientTypeUser)
                & Builders<Notification>.Filter.Eq(n => n.RecipientUserId, userId)
                & Builders<Notification>.Filter.Eq(n => n.EventKey, eventKey);
            var update = Builders<Notification>.Update
                .SetOnInsert(n => n.RecipientType, Notification.RecipientTypeUser)
                .SetOnInsert(n => n.RecipientUserId, userId)
                .SetOnInsert(n => n.EventKey, eventKey)
                .SetOnInsert(n => n.Titre, titre)
                .SetOnInsert(n => n.Message, message)
                .SetOnInsert(n => n.CommandeId, commande?.Id)
                .SetOnInsert(n => n.NumeroCommande, commande?.NumeroCommande)
                .SetOnInsert(n => n.DateCreation, DateTime.UtcNow)
                .SetOnInsert(n => n.Lu, false);

            await _context.Notifications.UpdateOneAsync(
                filter,
                update,
                new UpdateOptions { IsUpsert = true });
        }

        public async Task MarkAsReadAsync(string id, string? userId, bool isAdmin)
        {
            var filter = BuildOwnershipFilter(userId, isAdmin) & Builders<Notification>.Filter.Eq(n => n.Id, id);
            var update = Builders<Notification>.Update
                .Set(n => n.Lu, true)
                .Set(n => n.DateLecture, DateTime.UtcNow);

            await _context.Notifications.UpdateOneAsync(filter, update);
        }

        public async Task MarkAllAsReadAsync(string? userId, bool isAdmin)
        {
            var filter = BuildOwnershipFilter(userId, isAdmin)
                & Builders<Notification>.Filter.Eq(n => n.Lu, false);
            var update = Builders<Notification>.Update
                .Set(n => n.Lu, true)
                .Set(n => n.DateLecture, DateTime.UtcNow);

            await _context.Notifications.UpdateManyAsync(filter, update);
        }

        private async Task CreateAsync(Notification notification)
        {
            notification.DateCreation = DateTime.UtcNow;
            notification.Lu = false;
            await _context.Notifications.InsertOneAsync(notification);
        }

        private static FilterDefinition<Notification> BuildOwnershipFilter(string? userId, bool isAdmin)
        {
            if (isAdmin)
            {
                return Builders<Notification>.Filter.Eq(n => n.RecipientType, Notification.RecipientTypeAdmin);
            }

            return Builders<Notification>.Filter.Eq(n => n.RecipientType, Notification.RecipientTypeUser)
                & Builders<Notification>.Filter.Eq(n => n.RecipientUserId, userId);
        }
    }
}
