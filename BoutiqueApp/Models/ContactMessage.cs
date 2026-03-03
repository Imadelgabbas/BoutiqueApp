using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace BoutiqueApp.Models
{
    public class ContactMessage
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        [BsonElement("nom")]
        public string Nom { get; set; } = null!;

        [BsonElement("email")]
        public string Email { get; set; } = null!;

        [BsonElement("telephone")]
        public string? Telephone { get; set; }

        [BsonElement("sujet")]
        public string Sujet { get; set; } = null!;

        [BsonElement("message")]
        public string Message { get; set; } = null!;

        [BsonElement("dateCreation")]
        public DateTime DateCreation { get; set; } = DateTime.Now;

        [BsonElement("lu")]
        public bool Lu { get; set; } = false;
    }
}
