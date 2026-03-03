using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using System.ComponentModel.DataAnnotations;

namespace BoutiqueApp.Models
{
    public class User
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        [BsonElement("nom")]
        public string Nom { get; set; } = null!;

        [BsonElement("prenom")]
        public string Prenom { get; set; } = null!;

        [BsonElement("email")]
        public string Email { get; set; } = null!;

        [BsonElement("telephone")]
        [RegularExpression(@"^(0[5-7])[0-9]{8}$", ErrorMessage = "Format invalide (ex: 0612345678)")]
        public string? Telephone { get; set; }

        [BsonElement("adresse")]
        public string? Adresse { get; set; }

        [BsonElement("ville")]
        public string? Ville { get; set; }

        [BsonElement("codePostal")]
        public string? CodePostal { get; set; }

        [BsonElement("pays")]
        public string? Pays { get; set; }

        [BsonElement("motDePasse")]
        public string MotDePasse { get; set; } = null!;

        [BsonElement("role")]
        public string Role { get; set; } = "Client";

        [BsonElement("dateCreation")]
        public DateTime DateCreation { get; set; } = DateTime.Now;

        [BsonElement("actif")]
        public bool Actif { get; set; } = true;

        [BsonElement("isEmailConfirmed")]
        public bool IsEmailConfirmed { get; set; } = false;

        [BsonElement("emailConfirmToken")]
        public string? EmailConfirmToken { get; set; }

        [BsonElement("emailConfirmTokenExpiry")]
        public DateTime? EmailConfirmTokenExpiry { get; set; }
    }
}
