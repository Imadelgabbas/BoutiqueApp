using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace BoutiqueApp.Models
{
    public class Notification
    {
        public const string RecipientTypeUser = "User";
        public const string RecipientTypeAdmin = "Admin";

        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        [BsonElement("recipientUserId")]
        [BsonIgnoreIfNull]
        public string? RecipientUserId { get; set; }

        [BsonElement("recipientType")]
        public string RecipientType { get; set; } = RecipientTypeUser;

        [BsonElement("titre")]
        public string Titre { get; set; } = string.Empty;

        [BsonElement("message")]
        public string Message { get; set; } = string.Empty;

        [BsonElement("commandeId")]
        [BsonIgnoreIfNull]
        public string? CommandeId { get; set; }

        [BsonElement("numeroCommande")]
        [BsonIgnoreIfNull]
        public string? NumeroCommande { get; set; }

        [BsonElement("eventKey")]
        [BsonIgnoreIfNull]
        public string? EventKey { get; set; }

        [BsonElement("lu")]
        public bool Lu { get; set; }

        [BsonElement("dateCreation")]
        public DateTime DateCreation { get; set; } = DateTime.UtcNow;

        [BsonElement("dateLecture")]
        [BsonIgnoreIfNull]
        public DateTime? DateLecture { get; set; }
    }
}
