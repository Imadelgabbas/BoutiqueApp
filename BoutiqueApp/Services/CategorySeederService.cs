using BoutiqueApp.Data;
using BoutiqueApp.Models;
using MongoDB.Driver;

namespace BoutiqueApp.Services
{
    public class CategorySeederService
    {
        private readonly MongoDbContext _context;
        private readonly ILogger<CategorySeederService> _logger;

        public CategorySeederService(MongoDbContext context, ILogger<CategorySeederService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task SeedCategoriesAsync()
        {
            try
            {
                // Check if categories already exist
                var existingCategories = await _context.Categories.Find(_ => true).CountDocumentsAsync();
                if (existingCategories > 0)
                {
                    _logger.LogInformation("Categories already exist in database, skipping seed.");
                    return;
                }

                _logger.LogInformation("Starting category seeding...");

                // Get unique categories from products
                var produits = await _context.Produits.Find(_ => true).ToListAsync();
                var uniqueCategories = produits
                    .Where(p => !string.IsNullOrEmpty(p.Categorie))
                    .Select(p => p.Categorie!)
                    .Distinct()
                    .ToList();

                if (!uniqueCategories.Any())
                {
                    _logger.LogWarning("No categories found in products.");
                    return;
                }

                _logger.LogInformation($"Found {uniqueCategories.Count} unique categories: {string.Join(", ", uniqueCategories)}");

                // Define main categories (parent categories)
                var mainCategoryNames = new[] { "Femmes", "Hommes", "Enfant", "Chaussures", "Accessoires" };
                var categoriesToInsert = new List<Categorie>();
                var mainCategoryMap = new Dictionary<string, string>(); // name -> id

                // Create main categories
                int ordre = 1;
                foreach (var mainCatName in mainCategoryNames)
                {
                    if (uniqueCategories.Contains(mainCatName))
                    {
                        var mainCat = new Categorie
                        {
                            Nom = mainCatName,
                            Description = $"Cat�gorie {mainCatName}",
                            ParentId = null,
                            Ordre = ordre++,
                            Actif = true
                        };
                        categoriesToInsert.Add(mainCat);
                    }
                }

                // Insert main categories and get their IDs
                if (categoriesToInsert.Any())
                {
                    await _context.Categories.InsertManyAsync(categoriesToInsert);
                    _logger.LogInformation($"Inserted {categoriesToInsert.Count} main categories.");

                    // Retrieve inserted categories to get their IDs
                    var insertedMainCategories = await _context.Categories.Find(c => c.ParentId == null).ToListAsync();
                    foreach (var cat in insertedMainCategories)
                    {
                        if (!string.IsNullOrWhiteSpace(cat.Id))
                        {
                            mainCategoryMap[cat.Nom] = cat.Id;
                        }
                    }
                }

                // Create sub-categories for products that are not main categories
                var subCategoryNames = uniqueCategories.Where(c => !mainCategoryNames.Contains(c)).ToList();
                var subCategoriesToInsert = new List<Categorie>();

                if (subCategoryNames.Any())
                {
                    // For simplicity, assign sub-categories to "Femmes" as parent
                    var femmeId = mainCategoryMap.ContainsKey("Femmes") ? mainCategoryMap["Femmes"] : null;

                    ordre = 1;
                    foreach (var subCatName in subCategoryNames)
                    {
                        var subCat = new Categorie
                        {
                            Nom = subCatName,
                            Description = $"Sous-cat�gorie {subCatName}",
                            ParentId = femmeId,
                            Ordre = ordre++,
                            Actif = true
                        };
                        subCategoriesToInsert.Add(subCat);
                    }

                    if (subCategoriesToInsert.Any())
                    {
                        await _context.Categories.InsertManyAsync(subCategoriesToInsert);
                        _logger.LogInformation($"Inserted {subCategoriesToInsert.Count} sub-categories.");
                    }
                }

                _logger.LogInformation("Category seeding completed successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while seeding categories.");
                throw;
            }
        }
    }
}

