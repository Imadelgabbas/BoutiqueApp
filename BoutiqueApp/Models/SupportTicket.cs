using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace BoutiqueApp.Models
{
    public class SupportTicket
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        [BsonElement("userId")]
        public string UserId { get; set; } = null!;

        [BsonElement("userName")]
        public string? UserName { get; set; }

        [BsonElement("commandeId")]
        public string? CommandeId { get; set; }

        [BsonElement("numeroCommande")]
        public string? NumeroCommande { get; set; }

        [BsonElement("sujet")]
        public string Sujet { get; set; } = null!;

        [BsonElement("type")]
        public string Type { get; set; } = null!; // Annulation, Retour, Echange, Remboursement, Question, Autre

        [BsonElement("description")]
        public string Description { get; set; } = null!;

        [BsonElement("statut")]
        public string Statut { get; set; } = "Ouvert"; // Ouvert, EnCours, Resolu, Ferme

        [BsonElement("priorite")]
        public string Priorite { get; set; } = "Normal"; // Basse, Normal, Haute, Urgente

        [BsonElement("reponse")]
        public string? Reponse { get; set; }

        [BsonElement("dateCreation")]
        public DateTime DateCreation { get; set; } = DateTime.Now;

        [BsonElement("dateReponse")]
        public DateTime? DateReponse { get; set; }

        [BsonElement("dateFermeture")]
        public DateTime? DateFermeture { get; set; }
    }
}
