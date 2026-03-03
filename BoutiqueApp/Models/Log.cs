using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace BoutiqueApp.Models
{
    public class Log
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        [BsonElement("userId")]
        public string? UserId { get; set; }

        [BsonElement("userName")]
        public string? UserName { get; set; }

        [BsonElement("action")]
        public string Action { get; set; } = null!;

        [BsonElement("description")]
        public string? Description { get; set; }

        [BsonElement("entite")]
        public string? Entite { get; set; } // Produit, Commande, Paiement, User, etc.

        [BsonElement("entiteId")]
        public string? EntiteId { get; set; }

        [BsonElement("adresseIP")]
        public string? AdresseIP { get; set; }

        [BsonElement("dateAction")]
        public DateTime DateAction { get; set; } = DateTime.Now;

        [BsonElement("niveau")]
        public string Niveau { get; set; } = "Info"; // Info, Warning, Error
    }
}
