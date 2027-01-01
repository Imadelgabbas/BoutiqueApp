using BoutiqueApp.Data;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;
using MongoDB.Driver;
using MongoDB.Bson;

namespace BoutiqueApp.Services;

public class DeliveryOrderStore(MongoDbContext context) : IDeliveryOrderStore
{
    public Task<Commande?> GetAsync(string id) => context.Commandes.Find(c => c.Id == id).FirstOrDefaultAsync()!;

    public static FilterDefinition<Commande> MatchOriginal(Commande original)
    {
        var f = Builders<Commande>.Filter;
        var version = original.VersionSuivi == 0
            ? f.Or(f.Eq(c => c.VersionSuivi, 0), f.Exists("versionSuivi", false))
            : f.Eq(c => c.VersionSuivi, original.VersionSuivi);
        return f.And(f.Eq(c => c.Id, original.Id), version,
            f.Eq(c => c.Statut, original.Statut), f.Eq(c => c.StatutPaiement, original.StatutPaiement),
            f.Eq(c => c.Total, original.Total), f.Eq(c => c.LivreurId, original.LivreurId));
    }

    public async Task<bool> SaveAsync(Commande original, Commande updated)
    {
        // Keep unrelated fields untouched; the version and expected state reject stale requests.
        var before = original.ToBsonDocument();
        var after = updated.ToBsonDocument();
        var changes = new BsonDocument();
        foreach (var field in after)
            if (field.Name != "_id" && (!before.TryGetValue(field.Name, out var old) || !old.Equals(field.Value)))
                changes[field.Name] = field.Value;
        changes["versionSuivi"] = original.VersionSuivi + 1;
        var result = await context.Commandes.UpdateOneAsync(MatchOriginal(original), new BsonDocument("$set", changes));
        return result.ModifiedCount == 1;
    }
}
