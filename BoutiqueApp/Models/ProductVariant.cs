using MongoDB.Bson.Serialization.Attributes;

namespace BoutiqueApp.Models
{
    public class ProductVariant
    {
        [BsonElement("couleur")]
        public string Couleur { get; set; } = string.Empty;

        [BsonElement("taille")]
        public string Taille { get; set; } = string.Empty;

        [BsonElement("quantite")]
        public int Quantite { get; set; }
    }
}
