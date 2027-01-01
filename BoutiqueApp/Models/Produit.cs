using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using BoutiqueApp.Utilities;

namespace BoutiqueApp.Models
{
    public class Produit
    {
        private const int LowStockThreshold = 10;

        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        [BsonElement("nom")]
        public string Nom { get; set; } = null!;

        [BsonElement("description")]
        public string? Description { get; set; }

        [BsonElement("prix")]
        public decimal Prix { get; set; }

        [BsonElement("prixPromo")]
        public decimal? PrixPromo { get; set; }

        [BsonElement("categorieId")]
        public string? CategorieId { get; set; }

        [BsonElement("categorie")]
        public string? Categorie { get; set; }

        [BsonElement("sousCategorie")]
        public string? SousCategorie { get; set; }

        [BsonElement("tailles")]
        public List<string> Tailles { get; set; } = new List<string>();

        [BsonElement("couleurs")]
        public List<string> Couleurs { get; set; } = new List<string>();

        [BsonElement("images")]
        public List<string> Images { get; set; } = new List<string>();

        [BsonElement("productImages")]
        public List<ProductImage> ProductImages { get; set; } = new List<ProductImage>();

        [BsonElement("stockOperations")]
        public List<string> StockOperations { get; set; } = new();

        [BsonElement("stock")]
        public int Stock { get; set; }

        [BsonElement("stockParTaille")]
        public Dictionary<string, int> StockParTaille { get; set; } = new Dictionary<string, int>();

        [BsonElement("variantes")]
        public List<ProductVariant> Variantes { get; set; } = new List<ProductVariant>();

        [BsonElement("marque")]
        public string? Marque { get; set; }

        [BsonElement("dateAjout")]
        public DateTime DateAjout { get; set; } = DateTime.Now;

        [BsonElement("actif")]
        public bool Actif { get; set; } = true;

        [BsonElement("enPromotion")]
        public bool EnPromotion { get; set; } = false;

        [BsonIgnore]
        public int StockTotal
        {
            get
            {
                var effectiveVariants = GetEffectiveVariants();
                if (effectiveVariants.Count > 0)
                {
                    return effectiveVariants.Sum(variant => Math.Max(0, variant.Quantite));
                }

                var normalizedStockBySize = GetNormalizedStockBySize();
                if (normalizedStockBySize.Count > 0)
                {
                    return normalizedStockBySize.Values.Sum();
                }

                return Math.Max(0, Stock);
            }
        }

        [BsonIgnore]
        public bool EstEpuise => StockTotal <= 0;

        [BsonIgnore]
        public bool StockFaible => StockTotal > 0 && StockTotal < LowStockThreshold;

        [BsonIgnore]
        public bool HasDefinedVariants => GetEffectiveVariants().Count > 0;

        public void NormalizeInventoryData()
        {
            NormalizeImageData();
            Variantes = GetNormalizedVariants(Variantes);

            if (Variantes.Count > 0)
            {
                SyncLegacyFieldsFromVariants();
                return;
            }

            Tailles = GetNormalizedValueList(Tailles);
            Couleurs = GetNormalizedValueList(Couleurs);
            StockParTaille = GetNormalizedStockBySize();
            Stock = StockTotal;
        }

        public void NormalizeImageData()
        {
            ProductImages = GetNormalizedProductImages(ProductImages, Images);

            if (ProductImages.Count == 0)
            {
                Images = ImageUrlParser.Parse(Images);
                return;
            }

            Images = ProductImages
                .OrderBy(image => image.Ordre)
                .Select(image => NormalizeImageUrl(image.Url))
                .Where(url => !string.IsNullOrWhiteSpace(url))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public void InitializeStockBySize()
        {
            if ((StockParTaille == null || StockParTaille.Count == 0)
                && (Tailles == null || Tailles.Count == 0))
            {
                return;
            }

            var normalizedSizes = GetNormalizedSizeList();
            var normalizedStockBySize = GetNormalizedStockBySize();

            if (normalizedStockBySize.Count == 0 && normalizedSizes.Count > 0)
            {
                normalizedStockBySize = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

                if (Stock > 0)
                {
                    var baseStock = Stock / normalizedSizes.Count;
                    var remainder = Stock % normalizedSizes.Count;

                    for (var index = 0; index < normalizedSizes.Count; index++)
                    {
                        normalizedStockBySize[normalizedSizes[index]] = baseStock + (index < remainder ? 1 : 0);
                    }
                }
                else
                {
                    foreach (var size in normalizedSizes)
                    {
                        normalizedStockBySize[size] = 0;
                    }
                }
            }

            Tailles = normalizedSizes;
            StockParTaille = normalizedStockBySize;
            Stock = StockParTaille.Count > 0 ? StockParTaille.Values.Sum() : Math.Max(0, Stock);
        }

        public void EnsureVariantsInitializedFromLegacy()
        {
            if (GetNormalizedVariants(Variantes).Count > 0)
            {
                NormalizeInventoryData();
                return;
            }

            Variantes = BuildLegacyVariants();
            NormalizeInventoryData();
        }

        public List<ProductVariant> GetEffectiveVariants()
        {
            var normalizedVariants = GetNormalizedVariants(Variantes);
            if (normalizedVariants.Count > 0)
            {
                return normalizedVariants;
            }

            return BuildLegacyVariants();
        }

        public List<string> GetAvailableColors()
        {
            var effectiveVariants = GetEffectiveVariants();
            if (effectiveVariants.Count > 0)
            {
                return effectiveVariants
                    .Select(variant => NormalizeDimension(variant.Couleur))
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            return GetNormalizedColorList();
        }

        public List<ProductImage> GetEffectiveProductImages(string? couleur = null)
        {
            var normalizedImages = GetNormalizedProductImages(ProductImages, Images);
            if (normalizedImages.Count == 0)
            {
                return normalizedImages;
            }

            var normalizedColor = NormalizeDimension(couleur);
            if (string.IsNullOrWhiteSpace(normalizedColor))
            {
                return normalizedImages;
            }

            var colorSpecificImages = normalizedImages
                .Where(image => string.Equals(
                    NormalizeDimension(image.Couleur),
                    normalizedColor,
                    StringComparison.OrdinalIgnoreCase))
                .OrderBy(image => image.Ordre)
                .ToList();

            if (colorSpecificImages.Count > 0)
            {
                return colorSpecificImages;
            }

            var neutralImages = normalizedImages
                .Where(image => string.IsNullOrWhiteSpace(NormalizeDimension(image.Couleur)))
                .OrderBy(image => image.Ordre)
                .ToList();

            return neutralImages.Count > 0 ? neutralImages : normalizedImages;
        }

        public string GetPrimaryImage(string? couleur = null)
        {
            return GetEffectiveProductImages(couleur)
                .Select(image => NormalizeImageUrl(image.Url))
                .FirstOrDefault(url => !string.IsNullOrWhiteSpace(url))
                ?? ImageUrlParser.Parse(Images).FirstOrDefault()
                ?? "/images/default-shoe.jpg";
        }

        public List<string> GetAvailableSizes(string? couleur = null)
        {
            var normalizedColor = NormalizeDimension(couleur);
            var effectiveVariants = GetEffectiveVariants();
            if (effectiveVariants.Count > 0)
            {
                var query = effectiveVariants.AsEnumerable();

                if (!string.IsNullOrWhiteSpace(normalizedColor))
                {
                    query = query.Where(variant => string.Equals(
                        NormalizeDimension(variant.Couleur),
                        normalizedColor,
                        StringComparison.OrdinalIgnoreCase));
                }

                return query
                    .Select(variant => NormalizeDimension(variant.Taille))
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            return GetNormalizedSizeList();
        }

        public int GetStockForSize(string taille)
        {
            var normalizedSize = NormalizeDimension(taille);
            if (string.IsNullOrWhiteSpace(normalizedSize))
            {
                return StockTotal;
            }

            var effectiveVariants = GetEffectiveVariants();
            if (effectiveVariants.Count > 0)
            {
                return effectiveVariants
                    .Where(variant => string.Equals(
                        NormalizeDimension(variant.Taille),
                        normalizedSize,
                        StringComparison.OrdinalIgnoreCase))
                    .Sum(variant => Math.Max(0, variant.Quantite));
            }

            var normalizedStockBySize = GetNormalizedStockBySize();
            if (normalizedStockBySize.TryGetValue(normalizedSize, out var quantite))
            {
                return quantite;
            }

            return Math.Max(0, Stock);
        }

        public int GetStockForVariant(string? couleur, string? taille)
        {
            var normalizedColor = NormalizeDimension(couleur);
            var normalizedSize = NormalizeDimension(taille);
            var effectiveVariants = GetEffectiveVariants();

            if (effectiveVariants.Count > 0)
            {
                var query = effectiveVariants.AsEnumerable();

                if (!string.IsNullOrWhiteSpace(normalizedColor))
                {
                    query = query.Where(variant => string.Equals(
                        NormalizeDimension(variant.Couleur),
                        normalizedColor,
                        StringComparison.OrdinalIgnoreCase));
                }

                if (!string.IsNullOrWhiteSpace(normalizedSize))
                {
                    query = query.Where(variant => string.Equals(
                        NormalizeDimension(variant.Taille),
                        normalizedSize,
                        StringComparison.OrdinalIgnoreCase));
                }

                return query.Sum(variant => Math.Max(0, variant.Quantite));
            }

            if (!string.IsNullOrWhiteSpace(normalizedSize))
            {
                return GetStockForSize(normalizedSize);
            }

            return Math.Max(0, Stock);
        }

        public bool DecrementStockForSize(string taille, int quantite = 1)
        {
            return DecrementStockForVariant(null, taille, quantite);
        }

        public bool DecrementStockForVariant(string? couleur, string? taille, int quantite = 1)
        {
            if (quantite <= 0)
            {
                return true;
            }

            EnsureVariantsInitializedFromLegacy();

            if (Variantes.Count > 0)
            {
                var normalizedColor = NormalizeDimension(couleur);
                var normalizedSize = NormalizeDimension(taille);
                var targetVariant = Variantes.FirstOrDefault(variant =>
                    string.Equals(NormalizeDimension(variant.Couleur), normalizedColor, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(NormalizeDimension(variant.Taille), normalizedSize, StringComparison.OrdinalIgnoreCase));

                if (targetVariant == null || quantite > targetVariant.Quantite)
                {
                    return false;
                }

                targetVariant.Quantite -= quantite;
                NormalizeInventoryData();
                return true;
            }

            var normalizedStockBySize = GetNormalizedStockBySize();
            var normalizedRequestedSize = NormalizeDimension(taille);

            if (!string.IsNullOrWhiteSpace(normalizedRequestedSize)
                && normalizedStockBySize.TryGetValue(normalizedRequestedSize, out var sizeStock))
            {
                if (quantite > sizeStock)
                {
                    return false;
                }

                normalizedStockBySize[normalizedRequestedSize] = sizeStock - quantite;
                StockParTaille = normalizedStockBySize;
                Stock = StockParTaille.Values.Sum();
                return true;
            }

            if (quantite > Stock)
            {
                return false;
            }

            Stock -= quantite;
            return true;
        }

        public bool IncrementStockForSize(string taille, int quantite = 1)
        {
            return IncrementStockForVariant(null, taille, quantite);
        }

        public bool IncrementStockForVariant(string? couleur, string? taille, int quantite = 1)
        {
            if (quantite <= 0)
            {
                return true;
            }

            EnsureVariantsInitializedFromLegacy();

            if (Variantes.Count > 0)
            {
                var normalizedColor = NormalizeDimension(couleur);
                var normalizedSize = NormalizeDimension(taille);
                var targetVariant = Variantes.FirstOrDefault(variant =>
                    string.Equals(NormalizeDimension(variant.Couleur), normalizedColor, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(NormalizeDimension(variant.Taille), normalizedSize, StringComparison.OrdinalIgnoreCase));

                if (targetVariant == null)
                {
                    Variantes.Add(new ProductVariant
                    {
                        Couleur = normalizedColor,
                        Taille = normalizedSize,
                        Quantite = quantite
                    });
                }
                else
                {
                    targetVariant.Quantite += quantite;
                }

                NormalizeInventoryData();
                return true;
            }

            var normalizedStockBySize = GetNormalizedStockBySize();
            var normalizedRequestedSize = NormalizeDimension(taille);

            if (!string.IsNullOrWhiteSpace(normalizedRequestedSize)
                && (normalizedStockBySize.ContainsKey(normalizedRequestedSize)
                    || StockParTaille.Count > 0
                    || Tailles.Any(existingSize => string.Equals(
                        NormalizeDimension(existingSize),
                        normalizedRequestedSize,
                        StringComparison.OrdinalIgnoreCase))))
            {
                normalizedStockBySize[normalizedRequestedSize] =
                    normalizedStockBySize.TryGetValue(normalizedRequestedSize, out var sizeStock)
                        ? sizeStock + quantite
                        : quantite;

                StockParTaille = normalizedStockBySize;
                if (!Tailles.Any(existingSize => string.Equals(
                    NormalizeDimension(existingSize),
                    normalizedRequestedSize,
                    StringComparison.OrdinalIgnoreCase)))
                {
                    Tailles.Add(normalizedRequestedSize);
                }

                Stock = StockParTaille.Values.Sum();
                return true;
            }

            Stock += quantite;
            return true;
        }

        public string GetVariantSummaryShort(int maxColors = 3, int maxSizesPerColor = 4)
        {
            var effectiveVariants = GetEffectiveVariants();
            if (effectiveVariants.Count == 0)
            {
                return StockTotal > 0 ? $"Stock global: {StockTotal}" : "Aucune variante";
            }

            var groupedVariants = effectiveVariants
                .GroupBy(variant => NormalizeDimension(variant.Couleur), StringComparer.OrdinalIgnoreCase)
                .ToList();

            var summaryParts = new List<string>();
            foreach (var group in groupedVariants.Take(maxColors))
            {
                var sizeSummary = string.Join(
                    ", ",
                    group
                        .OrderBy(variant => NormalizeDimension(variant.Taille), StringComparer.OrdinalIgnoreCase)
                        .Take(maxSizesPerColor)
                        .Select(variant =>
                        {
                            var sizeLabel = string.IsNullOrWhiteSpace(variant.Taille) ? "Unique" : variant.Taille;
                            return $"{sizeLabel}({Math.Max(0, variant.Quantite)})";
                        }));

                if (group.Count() > maxSizesPerColor)
                {
                    sizeSummary += ", ...";
                }

                if (string.IsNullOrWhiteSpace(group.Key))
                {
                    summaryParts.Add(sizeSummary);
                }
                else
                {
                    summaryParts.Add($"{group.Key}: {sizeSummary}");
                }
            }

            if (groupedVariants.Count > maxColors)
            {
                summaryParts.Add("...");
            }

            return string.Join(" | ", summaryParts);
        }

        private void SyncLegacyFieldsFromVariants()
        {
            Variantes = GetNormalizedVariants(Variantes);
            Couleurs = Variantes
                .Select(variant => NormalizeDimension(variant.Couleur))
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            Tailles = Variantes
                .Select(variant => NormalizeDimension(variant.Taille))
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            StockParTaille = Variantes
                .Where(variant => !string.IsNullOrWhiteSpace(NormalizeDimension(variant.Taille)))
                .GroupBy(variant => NormalizeDimension(variant.Taille), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    group => group.Key,
                    group => group.Sum(variant => Math.Max(0, variant.Quantite)),
                    StringComparer.OrdinalIgnoreCase);
            Stock = Variantes.Sum(variant => Math.Max(0, variant.Quantite));
        }

        private List<ProductVariant> BuildLegacyVariants()
        {
            var normalizedSizes = GetNormalizedSizeList();
            var normalizedColors = GetNormalizedColorList();
            var normalizedStockBySize = GetNormalizedStockBySize();

            if (normalizedSizes.Count == 0 && normalizedStockBySize.Count > 0)
            {
                normalizedSizes = normalizedStockBySize.Keys.ToList();
            }

            if (normalizedSizes.Count == 0 && normalizedColors.Count > 0)
            {
                if (Stock <= 0)
                {
                    return normalizedColors
                        .Select(color => new ProductVariant
                        {
                            Couleur = color,
                            Taille = string.Empty,
                            Quantite = 0
                        })
                        .ToList();
                }

                var variantsByColor = new List<ProductVariant>();
                var baseQuantity = Stock / normalizedColors.Count;
                var remainder = Stock % normalizedColors.Count;

                for (var colorIndex = 0; colorIndex < normalizedColors.Count; colorIndex++)
                {
                    variantsByColor.Add(new ProductVariant
                    {
                        Couleur = normalizedColors[colorIndex],
                        Taille = string.Empty,
                        Quantite = baseQuantity + (colorIndex < remainder ? 1 : 0)
                    });
                }

                return variantsByColor;
            }

            if (normalizedSizes.Count == 0)
            {
                return new List<ProductVariant>();
            }

            if (normalizedColors.Count == 0)
            {
                return normalizedSizes
                    .Select((size, index) => new ProductVariant
                    {
                        Couleur = string.Empty,
                        Taille = size,
                        Quantite = GetLegacySizeStock(size, index, normalizedSizes, normalizedStockBySize)
                    })
                    .ToList();
            }

            var legacyVariants = new List<ProductVariant>();

            foreach (var (size, index) in normalizedSizes.Select((value, i) => (value, i)))
            {
                var sizeStock = GetLegacySizeStock(size, index, normalizedSizes, normalizedStockBySize);
                var baseQuantity = normalizedColors.Count > 0 ? sizeStock / normalizedColors.Count : sizeStock;
                var remainder = normalizedColors.Count > 0 ? sizeStock % normalizedColors.Count : 0;

                for (var colorIndex = 0; colorIndex < normalizedColors.Count; colorIndex++)
                {
                    legacyVariants.Add(new ProductVariant
                    {
                        Couleur = normalizedColors[colorIndex],
                        Taille = size,
                        Quantite = baseQuantity + (colorIndex < remainder ? 1 : 0)
                    });
                }
            }

            return legacyVariants;
        }

        private int GetLegacySizeStock(
            string size,
            int sizeIndex,
            IReadOnlyList<string> normalizedSizes,
            IReadOnlyDictionary<string, int> normalizedStockBySize)
        {
            if (normalizedStockBySize.TryGetValue(size, out var stockValue))
            {
                return Math.Max(0, stockValue);
            }

            if (Stock <= 0 || normalizedSizes.Count == 0)
            {
                return 0;
            }

            var baseStock = Stock / normalizedSizes.Count;
            var remainder = Stock % normalizedSizes.Count;
            return baseStock + (sizeIndex < remainder ? 1 : 0);
        }

        private Dictionary<string, int> GetNormalizedStockBySize()
        {
            var normalizedStockBySize = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (StockParTaille == null)
            {
                return normalizedStockBySize;
            }

            foreach (var entry in StockParTaille)
            {
                var normalizedSize = NormalizeDimension(entry.Key);
                if (string.IsNullOrWhiteSpace(normalizedSize))
                {
                    continue;
                }

                normalizedStockBySize[normalizedSize] = Math.Max(0, entry.Value);
            }

            return normalizedStockBySize;
        }

        private static List<ProductImage> GetNormalizedProductImages(
            IEnumerable<ProductImage>? productImages,
            IEnumerable<string>? legacyUrls)
        {
            var normalizedImages = new List<ProductImage>();
            var seenImageKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var maxOrder = -1;

            if (productImages != null)
            {
                foreach (var image in productImages)
                {
                    if (image == null)
                    {
                        continue;
                    }

                    var normalizedUrl = NormalizeImageUrl(image.Url);
                    if (string.IsNullOrWhiteSpace(normalizedUrl))
                    {
                        continue;
                    }

                    var normalizedColor = NormalizeDimension(image.Couleur);
                    var normalizedOrder = Math.Max(0, image.Ordre);
                    var imageKey = $"{normalizedUrl}::{normalizedColor}";
                    if (!seenImageKeys.Add(imageKey))
                    {
                        continue;
                    }

                    maxOrder = Math.Max(maxOrder, normalizedOrder);
                    normalizedImages.Add(new ProductImage
                    {
                        Url = normalizedUrl,
                        Couleur = normalizedColor,
                        Ordre = normalizedOrder
                    });
                }
            }

            var nextOrder = maxOrder + 1;
            foreach (var legacyUrl in ImageUrlParser.Parse(legacyUrls))
            {
                var normalizedUrl = NormalizeImageUrl(legacyUrl);
                if (string.IsNullOrWhiteSpace(normalizedUrl))
                {
                    continue;
                }

                var alreadyMapped = normalizedImages.Any(image =>
                    string.Equals(NormalizeImageUrl(image.Url), normalizedUrl, StringComparison.OrdinalIgnoreCase));
                if (alreadyMapped)
                {
                    continue;
                }

                normalizedImages.Add(new ProductImage
                {
                    Url = normalizedUrl,
                    Couleur = string.Empty,
                    Ordre = nextOrder++
                });
            }

            return normalizedImages
                .OrderBy(image => image.Ordre)
                .ThenBy(image => image.Url, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private List<string> GetNormalizedSizeList()
        {
            var normalizedSizes = GetNormalizedValueList(Tailles);
            if (normalizedSizes.Count > 0)
            {
                return normalizedSizes;
            }

            var normalizedStockBySize = GetNormalizedStockBySize();
            return normalizedStockBySize.Keys.ToList();
        }

        private List<string> GetNormalizedColorList()
        {
            return GetNormalizedValueList(Couleurs);
        }

        private static List<ProductVariant> GetNormalizedVariants(IEnumerable<ProductVariant>? variants)
        {
            var normalizedVariants = new List<ProductVariant>();
            if (variants == null)
            {
                return normalizedVariants;
            }

            var groupedVariants = new Dictionary<string, ProductVariant>(StringComparer.OrdinalIgnoreCase);
            foreach (var variant in variants)
            {
                if (variant == null)
                {
                    continue;
                }

                var normalizedColor = NormalizeDimension(variant.Couleur);
                var normalizedSize = NormalizeDimension(variant.Taille);
                var normalizedQuantity = Math.Max(0, variant.Quantite);
                var variantKey = $"{normalizedColor}::{normalizedSize}";

                if (groupedVariants.TryGetValue(variantKey, out var existingVariant))
                {
                    existingVariant.Quantite += normalizedQuantity;
                    continue;
                }

                groupedVariants[variantKey] = new ProductVariant
                {
                    Couleur = normalizedColor,
                    Taille = normalizedSize,
                    Quantite = normalizedQuantity
                };
            }

            normalizedVariants.AddRange(groupedVariants.Values);
            return normalizedVariants;
        }

        private static List<string> GetNormalizedValueList(IEnumerable<string>? values)
        {
            if (values == null)
            {
                return new List<string>();
            }

            return values
                .Select(NormalizeDimension)
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static string NormalizeDimension(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            return string.Join(" ", value.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim();
        }

        private static string NormalizeImageUrl(string? value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? string.Empty
                : value.Trim();
        }
    }
}
