using BoutiqueApp.Models;

namespace BoutiqueApp.Services.Interfaces
{
    public interface IHeroSettingsService
    {
        Task<HeroSettings> GetAsync();
        Task UpdateAsync(HeroSettings settings);
    }
}
