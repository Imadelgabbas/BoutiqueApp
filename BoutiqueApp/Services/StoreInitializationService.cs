using BoutiqueApp.Data;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace BoutiqueApp.Services
{
    public class StoreInitializationResult
    {
        public long ProductCount { get; set; }
        public long CategoryCount { get; set; }
        public bool SeededProducts { get; set; }
        public bool SeededCategories { get; set; }
    }

    public class StoreInitializationService
    {
        private readonly MongoDbContext _context;
        private readonly CategorySeederService _categorySeeder;
        private readonly LeatherShoesSeederService _productSeeder;
        private readonly SubcategoryInitializerService _subcategoryInitializer;
        private readonly ILogger<StoreInitializationService> _logger;
        private readonly MongoDbSettings _mongoSettings;

        public StoreInitializationService(
            MongoDbContext context,
            CategorySeederService categorySeeder,
            LeatherShoesSeederService productSeeder,
            SubcategoryInitializerService subcategoryInitializer,
            IOptions<MongoDbSettings> mongoOptions,
            ILogger<StoreInitializationService> logger)
        {
            _context = context;
            _categorySeeder = categorySeeder;
            _productSeeder = productSeeder;
            _subcategoryInitializer = subcategoryInitializer;
            _logger = logger;
            _mongoSettings = mongoOptions.Value;
        }

        public async Task<StoreInitializationResult> EnsureStoreDataAsync()
        {
            LogMongoConfiguration();

            try
            {
                var result = new StoreInitializationResult
                {
                    ProductCount = await _context.Produits.CountDocumentsAsync(_ => true),
                    CategoryCount = await _context.Categories.CountDocumentsAsync(_ => true)
                };

                _logger.LogInformation(
                    "MongoDB reachable. Current counts: Produits={ProductCount}, Categories={CategoryCount}",
                    result.ProductCount,
                    result.CategoryCount);

                if (result.ProductCount == 0)
                {
                    _logger.LogWarning("Produits collection is empty. Launching default product seeding.");
                    await _productSeeder.SeedProductsAsync();
                    result.ProductCount = await _context.Produits.CountDocumentsAsync(_ => true);
                    result.SeededProducts = true;
                }

                if (result.CategoryCount == 0)
                {
                    _logger.LogWarning("Categories collection is empty. Launching category seeding.");
                    await _categorySeeder.SeedCategoriesAsync();
                    result.CategoryCount = await _context.Categories.CountDocumentsAsync(_ => true);
                    result.SeededCategories = true;
                }

                await _subcategoryInitializer.InitializeSubcategoriesAsync();
                result.CategoryCount = await _context.Categories.CountDocumentsAsync(_ => true);

                _logger.LogInformation(
                    "Store initialization completed. Produits={ProductCount}, Categories={CategoryCount}, SeededProducts={SeededProducts}, SeededCategories={SeededCategories}",
                    result.ProductCount,
                    result.CategoryCount,
                    result.SeededProducts,
                    result.SeededCategories);

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "MongoDB initialization failed. ConnectionString={ConnectionString}, DatabaseName={DatabaseName}",
                    MaskConnectionString(_mongoSettings.ConnectionString),
                    _mongoSettings.DatabaseName);
                throw;
            }
        }

        private void LogMongoConfiguration()
        {
            var maskedConnectionString = MaskConnectionString(_mongoSettings.ConnectionString);
            var databaseName = string.IsNullOrWhiteSpace(_mongoSettings.DatabaseName)
                ? "(empty)"
                : _mongoSettings.DatabaseName;

            if (string.IsNullOrWhiteSpace(_mongoSettings.ConnectionString) || string.IsNullOrWhiteSpace(_mongoSettings.DatabaseName))
            {
                _logger.LogWarning(
                    "MongoDB settings loaded with missing values. ConnectionString={ConnectionString}, DatabaseName={DatabaseName}",
                    maskedConnectionString,
                    databaseName);
                return;
            }

            _logger.LogInformation(
                "MongoDB settings loaded. ConnectionString={ConnectionString}, DatabaseName={DatabaseName}",
                maskedConnectionString,
                databaseName);
        }

        private static string MaskConnectionString(string? connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                return "(empty)";
            }

            const string separator = "://";
            var separatorIndex = connectionString.IndexOf(separator, StringComparison.Ordinal);
            var atIndex = connectionString.IndexOf('@');

            if (separatorIndex >= 0 && atIndex > separatorIndex)
            {
                var credentialsStart = separatorIndex + separator.Length;
                var credentialsLength = atIndex - credentialsStart;
                var credentials = connectionString.Substring(credentialsStart, credentialsLength);
                var colonIndex = credentials.IndexOf(':');

                var maskedCredentials = colonIndex >= 0
                    ? credentials.Substring(0, colonIndex + 1) + "***"
                    : "***";

                return connectionString.Substring(0, credentialsStart)
                    + maskedCredentials
                    + connectionString.Substring(atIndex);
            }

            return connectionString;
        }
    }
}
