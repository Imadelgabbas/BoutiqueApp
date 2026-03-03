using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace BoutiqueApp.Models
{
    public class Panier
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        [BsonElement("userId")]
        public string UserId { get; set; } = null!;

        [BsonElement("items")]
        public List<PanierItem> Items { get; set; } = new List<PanierItem>();

        [BsonElement("dateCreation")]
        public DateTime DateCreation { get; set; } = DateTime.Now;

        [BsonElement("dateModification")]
        public DateTime DateModification { get; set; } = DateTime.Now;

        [BsonIgnore]
        public decimal Total => Items.Sum(i => i.SousTotal);
    }

    public class PanierItem
    {
        [BsonElement("produitId")]
        public string ProduitId { get; set; } = null!;

        [BsonElement("nomProduit")]
        public string NomProduit { get; set; } = null!;

        [BsonElement("prix")]
        public decimal Prix { get; set; }

        [BsonElement("quantite")]
        public int Quantite { get; set; }

        [BsonElement("taille")]
        public string? Taille { get; set; }

        [BsonElement("couleur")]
        public string? Couleur { get; set; }

        [BsonElement("image")]
        public string? Image { get; set; }

        [BsonIgnore]
        public decimal SousTotal => Prix * Quantite;
    }
}
