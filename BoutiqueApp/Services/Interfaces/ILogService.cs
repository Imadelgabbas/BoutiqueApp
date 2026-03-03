using BoutiqueApp.Models;

namespace BoutiqueApp.Services.Interfaces
{
    public interface ILogService
    {
        Task<List<Log>> GetAllAsync();
        Task<List<Log>> GetByUserIdAsync(string userId);
        Task<List<Log>> GetByEntiteAsync(string entite);
        Task<List<Log>> GetByDateRangeAsync(DateTime debut, DateTime fin);
        Task<Log> CreateAsync(Log log);
        Task DeleteAsync(string id);
    }
}
