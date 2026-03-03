using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace BoutiqueApp.Models
{
    public class Categorie
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        [BsonElement("nom")]
        public string Nom { get; set; } = null!;

        [BsonElement("description")]
        public string? Description { get; set; }

        [BsonElement("image")]
        public string? Image { get; set; }

        [BsonElement("parentId")]
        public string? ParentId { get; set; }

        [BsonElement("ordre")]
        public int Ordre { get; set; } = 0;

        [BsonElement("actif")]
        public bool Actif { get; set; } = true;
    }
}
