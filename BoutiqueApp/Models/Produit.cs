using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace BoutiqueApp.Models
{
    public class Produit
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        [BsonElement("nom")]
        public string Nom { get; set; } = null!;

        [BsonElement("description")]
        public string? Description { get; set; }

        [BsonElement("prix")]
        public decimal Prix { get; set; }

        [BsonElement("prixPromo")]
        public decimal? PrixPromo { get; set; }

        [BsonElement("categorieId")]
        public string? CategorieId { get; set; }

        [BsonElement("categorie")]
        public string? Categorie { get; set; }

        [BsonElement("sousCategorie")]
        public string? SousCategorie { get; set; }

        [BsonElement("tailles")]
        public List<string> Tailles { get; set; } = new List<string>();

        [BsonElement("couleurs")]
        public List<string> Couleurs { get; set; } = new List<string>();

        [BsonElement("images")]
        public List<string> Images { get; set; } = new List<string>();

        [BsonElement("stock")]
        public int Stock { get; set; }

        [BsonElement("marque")]
        public string? Marque { get; set; }

        [BsonElement("dateAjout")]
        public DateTime DateAjout { get; set; } = DateTime.Now;

        [BsonElement("actif")]
        public bool Actif { get; set; } = true;

        [BsonElement("enPromotion")]
        public bool EnPromotion { get; set; } = false;
    }
}
