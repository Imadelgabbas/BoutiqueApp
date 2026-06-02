using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace BoutiqueApp.Models
{
    public class HeroSettings
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        // Left panel (hero-story-panel)
        [BsonElement("backgroundImagePath")]
        public string BackgroundImagePath { get; set; } = "/images/homme.jpg";

        [BsonElement("title")]
        public string Title { get; set; } = "Maison Cuir";

        [BsonElement("subtitle")]
        public string Subtitle { get; set; } = "CHAUSSURES & SANDALES EN CUIR";

        [BsonElement("description")]
        public string Description { get; set; } = "Des pièces en cuir premium au style net, élégant et intemporel.";

        [BsonElement("buttonText1")]
        public string ButtonText1 { get; set; } = "Découvrir la collection";

        [BsonElement("buttonText2")]
        public string ButtonText2 { get; set; } = "Voir les produits";

        // Right panel (hero-product-panel)
        [BsonElement("productImagePath")]
        public string ProductImagePath { get; set; } = "/images/default-shoe.jpg";

        [BsonElement("collectionLabel")]
        public string CollectionLabel { get; set; } = "Collection signature";

        [BsonElement("tags")]
        public List<string> Tags { get; set; } = new()
        {
            "Cuir premium",
            "Finitions soignées",
            "Palette beige et brun"
        };

        [BsonElement("lastUpdated")]
        public DateTime LastUpdated { get; set; } = DateTime.UtcNow;

        [BsonElement("updatedBy")]
        public string UpdatedBy { get; set; } = "";
    }
}
