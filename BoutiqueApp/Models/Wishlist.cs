using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace BoutiqueApp.Models
{
    public class Wishlist
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        [BsonElement("userId")]
        public string UserId { get; set; } = null!;

        [BsonElement("items")]
        public List<WishlistItem> Items { get; set; } = new List<WishlistItem>();

        [BsonElement("dateCreation")]
        public DateTime DateCreation { get; set; } = DateTime.Now;

        [BsonElement("dateModification")]
        public DateTime DateModification { get; set; } = DateTime.Now;
    }

    public class WishlistItem
    {
        [BsonElement("productId")]
        public string ProductId { get; set; } = null!;

        [BsonElement("dateAjout")]
        public DateTime DateAjout { get; set; } = DateTime.Now;
    }
}
