using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace BoutiqueApp.Models
{
    public class Paiement
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        [BsonElement("commandeId")]
        public string CommandeId { get; set; } = null!;

        [BsonElement("userId")]
        public string UserId { get; set; } = null!;

        [BsonElement("montant")]
        public decimal Montant { get; set; }

        [BsonElement("methodePaiement")]
        public string MethodePaiement { get; set; } = null!; // CarteEnLigne, SurPlace

        [BsonElement("typePaiement")]
        public string TypePaiement { get; set; } = null!; // EnLigne, SurPlace

        [BsonElement("statut")]
        public string Statut { get; set; } = "EnAttente"; // EnAttente, Complete, Annule, Rembourse, AttenteConfirmation

        [BsonElement("numeroCarte")]
        public string? NumeroCarte { get; set; } // Derniers 4 chiffres seulement

        [BsonElement("nomTitulaire")]
        public string? NomTitulaire { get; set; }

        [BsonElement("dateExpiration")]
        public string? DateExpiration { get; set; }

        [BsonElement("datePaiement")]
        public DateTime DatePaiement { get; set; } = DateTime.Now;

        [BsonElement("dateConfirmation")]
        public DateTime? DateConfirmation { get; set; }

        [BsonElement("reference")]
        public string? Reference { get; set; }

        [BsonElement("notes")]
        public string? Notes { get; set; }
    }
}
