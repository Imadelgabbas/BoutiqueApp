using BoutiqueApp.Data;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;
using MongoDB.Driver;

namespace BoutiqueApp.Services
{
    public class SettingsService : ISettingsService
    {
        private readonly MongoDbContext _context;

        public SettingsService(MongoDbContext context)
        {
            _context = context;
        }

        public async Task<Settings?> GetSettingsAsync()
        {
            return await _context.Settings.Find(_ => true).FirstOrDefaultAsync();
        }

        public async Task UpdateSettingsAsync(Settings settings)
        {
            var existing = await _context.Settings.Find(_ => true).FirstOrDefaultAsync();
            if (existing == null)
            {
                await _context.Settings.InsertOneAsync(settings);
            }
            else
            {
                settings.Id = existing.Id;
                await _context.Settings.ReplaceOneAsync(s => s.Id == existing.Id, settings);
            }
        }
    }
}
