using MongoDB.Driver;
using BoutiqueApp.Data;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;

namespace BoutiqueApp.Services
{
    public class LogService : ILogService
    {
        private readonly MongoDbContext _context;

        public LogService(MongoDbContext context)
        {
            _context = context;
        }

        public async Task<List<Log>> GetAllAsync()
        {
            return await _context.Logs.Find(_ => true).SortByDescending(l => l.DateAction).ToListAsync();
        }

        public async Task<List<Log>> GetByUserIdAsync(string userId)
        {
            return await _context.Logs.Find(l => l.UserId == userId).SortByDescending(l => l.DateAction).ToListAsync();
        }

        public async Task<List<Log>> GetByEntiteAsync(string entite)
        {
            return await _context.Logs.Find(l => l.Entite == entite).SortByDescending(l => l.DateAction).ToListAsync();
        }

        public async Task<List<Log>> GetByDateRangeAsync(DateTime debut, DateTime fin)
        {
            return await _context.Logs.Find(l => l.DateAction >= debut && l.DateAction <= fin)
                .SortByDescending(l => l.DateAction).ToListAsync();
        }

        public async Task<Log> CreateAsync(Log log)
        {
            await _context.Logs.InsertOneAsync(log);
            return log;
        }

        public async Task DeleteAsync(string id)
        {
            await _context.Logs.DeleteOneAsync(l => l.Id == id);
        }
    }
}
