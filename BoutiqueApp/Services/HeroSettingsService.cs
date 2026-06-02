using BoutiqueApp.Data;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;
using MongoDB.Driver;

namespace BoutiqueApp.Services
{
    public class HeroSettingsService : IHeroSettingsService
    {
        private readonly MongoDbContext _context;

        public HeroSettingsService(MongoDbContext context)
        {
            _context = context;
        }

        public async Task<HeroSettings> GetAsync()
        {
            var settings = await _context.HeroSettings.Find(_ => true).FirstOrDefaultAsync();
            return settings ?? new HeroSettings(); // Return defaults if not set
        }

        public async Task UpdateAsync(HeroSettings settings)
        {
            settings.LastUpdated = DateTime.UtcNow;
            var existing = await _context.HeroSettings.Find(_ => true).FirstOrDefaultAsync();
            
            if (existing == null)
            {
                await _context.HeroSettings.InsertOneAsync(settings);
            }
            else
            {
                settings.Id = existing.Id;
                await _context.HeroSettings.ReplaceOneAsync(
                    x => x.Id == existing.Id, settings);
            }
        }
    }
}
