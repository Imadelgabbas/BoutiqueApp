using MongoDB.Driver;
using BoutiqueApp.Data;
using BoutiqueApp.Models;

namespace BoutiqueApp.Services
{
    public class ContactMessageService
    {
        private readonly MongoDbContext _context;

        public ContactMessageService(MongoDbContext context)
        {
            _context = context;
        }

        public async Task<ContactMessage> CreateAsync(ContactMessage message)
        {
            await _context.ContactMessages.InsertOneAsync(message);
            return message;
        }

        public async Task<List<ContactMessage>> GetAllAsync()
        {
            return await _context.ContactMessages.Find(_ => true).SortByDescending(m => m.DateCreation).ToListAsync();
        }

        public async Task<List<ContactMessage>> GetUnreadAsync()
        {
            return await _context.ContactMessages.Find(m => !m.Lu).SortByDescending(m => m.DateCreation).ToListAsync();
        }

        public async Task MarkAsReadAsync(string id)
        {
            var update = Builders<ContactMessage>.Update.Set(m => m.Lu, true);
            await _context.ContactMessages.UpdateOneAsync(m => m.Id == id, update);
        }

        public async Task DeleteAsync(string id)
        {
            await _context.ContactMessages.DeleteOneAsync(m => m.Id == id);
        }
    }
}
