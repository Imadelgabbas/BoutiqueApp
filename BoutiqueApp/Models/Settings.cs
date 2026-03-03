using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace BoutiqueApp.Models
{
    public class Settings
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        [BsonElement("fraisLivraisonDefault")]
        public decimal FraisLivraisonDefault { get; set; } = 50; // Frais de livraison par défaut en DH

        [BsonElement("montantMinLivraisonGratuite")]
        public decimal MontantMinLivraisonGratuite { get; set; } = 500; // Montant minimum pour livraison gratuite en DH

        [BsonElement("dateModification")]
        public DateTime DateModification { get; set; } = DateTime.Now;

        [BsonElement("notes")]
        public string? Notes { get; set; }
    }
}
