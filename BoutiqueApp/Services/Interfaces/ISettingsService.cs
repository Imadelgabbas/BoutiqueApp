using BoutiqueApp.Models;

namespace BoutiqueApp.Services.Interfaces
{
    public interface ISettingsService
    {
        Task<Settings?> GetSettingsAsync();
        Task UpdateSettingsAsync(Settings settings);
    }
}
