using MongoDB.Bson.Serialization.Attributes;

namespace BoutiqueApp.Models;

public class DeliveryEvent
{
    public DateTime DateUtc { get; set; }
    public string Action { get; set; } = "";
    public string ActorId { get; set; } = "";
    public string ActorName { get; set; } = "";
    public string ActorRole { get; set; } = "";
    public bool IsExceptional { get; set; }
    public string Note { get; set; } = "";
}
