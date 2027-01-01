using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using System.Globalization;

namespace BoutiqueApp.Services;

public class CashDeliveryService(
    IDeliveryOrderStore orders,
    IUserService users,
    IProduitService products,
    INotificationService notifications) : ICashDeliveryService
{
    public async Task<DeliveryResult> ExecuteAsync(string id, string actorId, string action, string? note = null)
    {
        if (!ObjectId.TryParse(id, out _) || !ObjectId.TryParse(actorId, out _)) return new(false, "Identifiant invalide.");
        var actor = await users.GetByIdAsync(actorId);
        var original = await orders.GetAsync(id);
        if (actor == null || original == null) return new(false, "Commande ou utilisateur introuvable.");
        if (note?.Length > 1000) return new(false, "La note est limitée à 1 000 caractères.");
        var updated = BsonSerializer.Deserialize<Commande>(original.ToBson());
        var error = DeliveryWorkflow.Apply(updated, actor, action, note, DateTime.UtcNow);
        if (error != null) return new(false, error);
        if (!await orders.SaveAsync(original, updated)) return new(false, "La commande a changé. Actualisez la page avant de réessayer.");
        if (action == "return")
        {
            // Product operation keys let a retry finish a partial return without adding stock twice.
            for (var index = 0; index < original.Items.Count; index++)
            {
                var item = original.Items[index];
                if (!await products.ReturnOrderStockAsync(item.ProduitId, item.Couleur, item.Taille, item.Quantite, $"return:{id}:{index}"))
                    return new(false, "Retour incomplet. Vérifiez le produit puis reprenez la confirmation du retour.");
            }
            var current = await orders.GetAsync(id);
            if (current == null) return new(false, "Commande introuvable.");
            if (current.RetourStockConfirme)
            {
                await NotifyClientSafelyAsync(current, "returned");
                return new(true, "Retour déjà confirmé.");
            }
            var finished = BsonSerializer.Deserialize<Commande>(current.ToBson());
            finished.RetourStockConfirme = true;
            finished.RetourStockEnCours = false;
            finished.Statut = "Annulee";
            finished.HistoriqueLivraison.Add(new DeliveryEvent { DateUtc = DateTime.UtcNow, Action = "returned", ActorId = actor.Id!,
                ActorName = $"{actor.Prenom} {actor.Nom}".Trim(), ActorRole = RolePermissions.NormalizeRoleForStorage(actor.Role),
                Note = "Articles reçus et stock remis à disposition." });
            if (!await orders.SaveAsync(current, finished)) return new(false, "Actualisez la page pour vérifier la fin du retour.");
            await NotifyClientSafelyAsync(finished, "returned");
        }
        else
        {
            await NotifyClientSafelyAsync(updated, action);
        }

        return new(true, action switch {
            "collect" => "Encaissement enregistré. Les fonds restent à remettre à l’administrateur.",
            "remit" => "Réception des fonds confirmée.",
            "deliver" => "Livraison confirmée. L’encaissement se confirme séparément.",
            "return" => "Retour physique confirmé et stock remis à disposition.",
            _ => "Suivi de la commande mis à jour." });
    }

    private async Task NotifyClientSafelyAsync(Commande commande, string action)
    {
        var deliveryEvent = commande.HistoriqueLivraison.LastOrDefault(item =>
            string.Equals(item.Action, action, StringComparison.OrdinalIgnoreCase));
        if (deliveryEvent == null)
        {
            return;
        }

        var notification = action switch
        {
            "start" => ("Commande en livraison", "Votre commande est partie en livraison."),
            "deliver" => ("Commande livrée", "Votre commande a été livrée."),
            "fail" => ("Échec de livraison", "La livraison de votre commande n’a pas pu être effectuée."),
            "collect" when string.Equals(commande.MethodePaiement, "SurPlace", StringComparison.OrdinalIgnoreCase)
                => ("Paiement reçu", $"Paiement reçu — votre paiement de {commande.MontantEncaisse.ToString("N2", CultureInfo.GetCultureInfo("fr-FR"))} DH a bien été enregistré."),
            "returned" => ("Commande annulée", "Le retour physique a été confirmé et votre commande est annulée."),
            _ => default
        };
        if (string.IsNullOrWhiteSpace(notification.Item1))
        {
            return;
        }

        try
        {
            var eventKey = $"commande:{commande.Id}:livraison:{action}:{deliveryEvent.DateUtc.Ticks}";
            await notifications.CreateForUserOnceAsync(
                commande.UserId,
                eventKey,
                notification.Item1,
                notification.Item2,
                commande);
        }
        catch
        {
            // Le suivi de livraison reste valide même si une notification ne peut pas être créée.
        }
    }
}
