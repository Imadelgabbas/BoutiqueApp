using Microsoft.AspNetCore.Http;

namespace BoutiqueApp.Services.Interfaces
{
    public interface IImageUploadService
    {
        Task<string> UploadProductImageAsync(IFormFile file, CancellationToken cancellationToken = default);
    }
}
