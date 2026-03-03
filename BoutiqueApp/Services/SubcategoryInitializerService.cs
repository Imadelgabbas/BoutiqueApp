using BoutiqueApp.Data;
using BoutiqueApp.Models;
using MongoDB.Driver;

namespace BoutiqueApp.Services
{
    public class SubcategoryInitializerService
    {
        private readonly MongoDbContext _context;
        private readonly ILogger<SubcategoryInitializerService> _logger;

        public SubcategoryInitializerService(MongoDbContext context, ILogger<SubcategoryInitializerService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task InitializeSubcategoriesAsync()
        {
            try
            {
                _logger.LogInformation("Starting subcategory initialization...");

                // Define subcategories for each main category
                var subcategoriesMap = new Dictionary<string, List<string>>
                {
                    { "Femmes", new List<string> { "Jeans", "T-shirt", "Hoodie", "Chaussures" } },
                    { "Hommes", new List<string> { "Jeans", "T-shirt", "Hoodie", "Chaussures" } },
                    { "Chaussures", new List<string> { "Baskets", "Talons", "Plates-formes", "Sandales" } }
                };

                // Get all main categories (those without parentId)
                var mainCategories = await _context.Categories
                    .Find(c => c.ParentId == null)
                    .ToListAsync();

                foreach (var mainCat in mainCategories)
                {
                    if (subcategoriesMap.ContainsKey(mainCat.Nom))
                    {
                        // Check if subcategories already exist for this category
                        var existingSubcats = await _context.Categories
                            .Find(c => c.ParentId == mainCat.Id)
                            .CountDocumentsAsync();

                        if (existingSubcats == 0)
                        {
                            var subcategoriesList = subcategoriesMap[mainCat.Nom];
                            var subCatsToInsert = new List<Categorie>();

                            int ordre = 1;
                            foreach (var subName in subcategoriesList)
                            {
                                subCatsToInsert.Add(new Categorie
                                {
                                    Nom = subName,
                                    Description = $"{subName} - {mainCat.Nom}",
                                    ParentId = mainCat.Id,
                                    Ordre = ordre++,
                                    Actif = true
                                });
                            }

                            if (subCatsToInsert.Any())
                            {
                                await _context.Categories.InsertManyAsync(subCatsToInsert);
                                _logger.LogInformation($"Created {subCatsToInsert.Count} subcategories for {mainCat.Nom}");
                            }
                        }
                        else
                        {
                            _logger.LogInformation($"Subcategories already exist for {mainCat.Nom}");
                        }
                    }
                }

                _logger.LogInformation("Subcategory initialization completed successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while initializing subcategories.");
                throw;
            }
        }
    }
}
