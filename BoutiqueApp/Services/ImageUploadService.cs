using BoutiqueApp.Data;
using BoutiqueApp.Services.Interfaces;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace BoutiqueApp.Services
{
    public class ImageUploadService : IImageUploadService
    {
        private static readonly string[] AllowedExtensions =
        {
            ".jpg",
            ".jpeg",
            ".png",
            ".webp",
            ".gif",
            ".bmp",
            ".avif"
        };

        private readonly CloudinarySettings _settings;
        private readonly ILogger<ImageUploadService> _logger;
        private readonly Lazy<Cloudinary> _cloudinary;

        public ImageUploadService(
            IOptions<CloudinarySettings> cloudinaryOptions,
            ILogger<ImageUploadService> logger)
        {
            _settings = cloudinaryOptions.Value;
            _logger = logger;
            _cloudinary = new Lazy<Cloudinary>(CreateClient);
        }

        public async Task<string> UploadProductImageAsync(IFormFile file, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(file);

            if (!_settings.IsConfigured)
            {
                throw new InvalidOperationException("Cloudinary n'est pas configure. Ajoutez CloudName, ApiKey et ApiSecret dans appsettings.");
            }

            if (file.Length <= 0)
            {
                throw new InvalidOperationException("Le fichier image selectionne est vide.");
            }

            if (!IsSupportedImage(file))
            {
                throw new InvalidOperationException("Seuls les fichiers image JPG, PNG, WEBP, GIF, BMP et AVIF sont acceptes.");
            }

            cancellationToken.ThrowIfCancellationRequested();

            await using var stream = file.OpenReadStream();
            var uploadParams = new ImageUploadParams
            {
                File = new FileDescription(file.FileName, stream),
                Folder = string.IsNullOrWhiteSpace(_settings.Folder) ? null : _settings.Folder.Trim(),
                UseFilename = true,
                UniqueFilename = true,
                Overwrite = false
            };

            var result = await _cloudinary.Value.UploadAsync(uploadParams);
            if (result.Error != null)
            {
                _logger.LogWarning(
                    "Cloudinary upload failed for file {FileName}: {ErrorMessage}",
                    file.FileName,
                    result.Error.Message);
                throw new InvalidOperationException($"Echec de l'upload Cloudinary: {result.Error.Message}");
            }

            var uploadedUrl = result.SecureUrl?.ToString() ?? result.Url?.ToString();
            if (string.IsNullOrWhiteSpace(uploadedUrl))
            {
                throw new InvalidOperationException("Cloudinary n'a retourne aucune URL exploitable pour l'image envoyee.");
            }

            return uploadedUrl;
        }

        private Cloudinary CreateClient()
        {
            var account = new Account(_settings.CloudName, _settings.ApiKey, _settings.ApiSecret);
            var cloudinary = new Cloudinary(account);
            cloudinary.Api.Secure = true;
            return cloudinary;
        }

        private static bool IsSupportedImage(IFormFile file)
        {
            if (!string.IsNullOrWhiteSpace(file.ContentType)
                && file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var extension = Path.GetExtension(file.FileName ?? string.Empty);
            return AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
        }
    }
}
