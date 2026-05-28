using MongoDB.Bson.Serialization.Attributes;

namespace BoutiqueApp.Models
{
    public class ProductImage
    {
        [BsonElement("url")]
        public string Url { get; set; } = string.Empty;

        [BsonElement("couleur")]
        public string Couleur { get; set; } = string.Empty;

        [BsonElement("ordre")]
        public int Ordre { get; set; }
    }
}
