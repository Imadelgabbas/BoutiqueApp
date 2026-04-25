using BoutiqueApp.Data;
using BoutiqueApp.Models;
using MongoDB.Driver;

namespace BoutiqueApp.Services
{
    public class LeatherShoesSeederService
    {
        private readonly MongoDbContext _context;
        private readonly ILogger<LeatherShoesSeederService> _logger;

        public LeatherShoesSeederService(MongoDbContext context, ILogger<LeatherShoesSeederService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task SeedProductsAsync()
        {
            try
            {
                var existingProducts = await _context.Produits.CountDocumentsAsync(_ => true);
                if (existingProducts > 0)
                {
                    _logger.LogInformation(
                        "Products already exist in database, skipping product seed. Count={ProductCount}",
                        existingProducts);
                    return;
                }

                _logger.LogInformation("Starting leather shoes product seeding...");

                var products = new List<Produit>
                {
                    new Produit
                    {
                        Nom = "Derby Heritage",
                        Description = "Chaussure derby en cuir avec finition artisanale.",
                        Prix = 1299m,
                        PrixPromo = 1099m,
                        Categorie = "Hommes",
                        SousCategorie = "Chaussures",
                        Tailles = new List<string> { "40", "41", "42", "43", "44" },
                        Couleurs = new List<string> { "Noir", "Marron" },
                        Images = new List<string> { "/images/shoe.jpg.jpeg" },
                        Stock = 12,
                        Marque = "Maison Cuir",
                        DateAjout = DateTime.UtcNow,
                        Actif = true,
                        EnPromotion = true
                    },
                    new Produit
                    {
                        Nom = "Mocassin Signature",
                        Description = "Mocassin en cuir souple pour un confort quotidien.",
                        Prix = 999m,
                        Categorie = "Hommes",
                        SousCategorie = "Chaussures",
                        Tailles = new List<string> { "39", "40", "41", "42", "43" },
                        Couleurs = new List<string> { "Camel", "Marron" },
                        Images = new List<string> { "/images/shoe.jpg.jpeg" },
                        Stock = 10,
                        Marque = "Maison Cuir",
                        DateAjout = DateTime.UtcNow,
                        Actif = true,
                        EnPromotion = false
                    },
                    new Produit
                    {
                        Nom = "Sandales Riviera",
                        Description = "Sandales en cuir naturel avec bride elegante.",
                        Prix = 799m,
                        PrixPromo = 699m,
                        Categorie = "Femmes",
                        SousCategorie = "Sandales",
                        Tailles = new List<string> { "36", "37", "38", "39", "40" },
                        Couleurs = new List<string> { "Beige", "Noir" },
                        Images = new List<string> { "/images/shoe.jpg.jpeg" },
                        Stock = 14,
                        Marque = "Maison Cuir",
                        DateAjout = DateTime.UtcNow,
                        Actif = true,
                        EnPromotion = true
                    },
                    new Produit
                    {
                        Nom = "Sneakers Atelier",
                        Description = "Sneakers en cuir premium au style epure.",
                        Prix = 1149m,
                        Categorie = "Chaussures",
                        SousCategorie = "Baskets",
                        Tailles = new List<string> { "39", "40", "41", "42", "43", "44" },
                        Couleurs = new List<string> { "Blanc casse", "Noir" },
                        Images = new List<string> { "/images/shoe.jpg.jpeg" },
                        Stock = 16,
                        Marque = "Maison Cuir",
                        DateAjout = DateTime.UtcNow,
                        Actif = true,
                        EnPromotion = false
                    }
                };

                await _context.Produits.InsertManyAsync(products);
                _logger.LogInformation("Inserted {ProductCount} default leather products.", products.Count);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while seeding leather products.");
                throw;
            }
        }
    }
}
