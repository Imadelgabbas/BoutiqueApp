using BoutiqueApp.Models;

namespace BoutiqueApp.Utilities;

public static class DeliveryWorkflow
{
    public static bool IsReady(string state) => state is "Approuvee" or "Confirmée" or "Confirmee" or "EnPreparation";
    public static bool IsInTransit(string state) => state is "Expediee" or "LivraisonEnCours";
    public static bool HasRecordedPayment(Commande c) => c.DateEncaissement != null || c.StatutPaiement == "Paye" || c.PaiementEncaisse == true;
    public static bool IsCollectionClosedWithoutPayment(Commande c) => c.Statut is "EchecLivraison" or "Annulee" or "Refusee";
    public static decimal AmountToCollect(Commande c) => IsCollectionClosedWithoutPayment(c) || HasRecordedPayment(c) ? 0m : c.Total;
    public static string PaymentLabel(Commande c) => IsCollectionClosedWithoutPayment(c) ? "Aucun encaissement requis"
        : c.DateRemiseFonds != null ? "Fonds remis à l’administrateur"
        : c.DateEncaissement != null ? "Encaissé — fonds à remettre"
        : HasRecordedPayment(c) ? "Ancien paiement — à rapprocher" : "Non encaissé";

    public static bool CanApply(Commande c, User actor, string action, string? note = null)
        => Validate(c, actor, action, note) == null;

    private static string? Validate(Commande c, User actor, string action, string? note)
    {
        var supervisor = RolePermissions.CanSuperviseOrders(actor.Role);
        var assigned = RolePermissions.CanOperateAssignedDelivery(actor.Role, actor.Id, c);
        if (!actor.Actif) return "Votre compte n’est pas autorisé à effectuer cette opération.";
        if (c.RetourStockEnCours && action != "return") return "Le retour de stock doit être terminé avant toute autre opération.";
        return action switch
        {
            "prepare" when !supervisor || !IsReady(c.Statut) || c.Statut == "EnPreparation"
                => "Préparation non autorisée dans cet état.",
            "start" when !assigned
                => "Seul le livreur assigné peut démarrer cette livraison.",
            "start" when !IsReady(c.Statut) && c.Statut != "EchecLivraison"
                => "La commande ne peut pas partir en livraison.",
            "start" when c.RetourStockConfirme || string.IsNullOrWhiteSpace(c.LivreurId)
                => "Un livreur doit être affecté et le stock doit rester réservé.",
            "deliver" when !assigned
                => "Seul le livreur assigné peut confirmer la livraison.",
            "deliver" when !IsInTransit(c.Statut)
                => "Seule une commande en livraison peut être déclarée livrée.",
            "collect" when !RolePermissions.CanRecordDeliveredPayment(actor.Role, actor.Id, c)
                => "Vous n’avez pas accès à cet encaissement.",
            "collect" when supervisor && string.IsNullOrWhiteSpace(note)
                => "Un motif est obligatoire pour un encaissement administratif exceptionnel.",
            "collect" when c.Statut != "Livree" || HasRecordedPayment(c)
                => "Encaissement impossible ou déjà enregistré.",
            "collect" when c.Total <= 0
                => "Le montant de la commande doit être vérifié.",
            "remit" when !supervisor || c.DateEncaissement == null || c.DateRemiseFonds != null
                => "Remise des fonds impossible ou déjà confirmée.",
            "fail" when !assigned
                => "Seul le livreur assigné peut signaler l’échec de la livraison.",
            "fail" when !IsInTransit(c.Statut) || string.IsNullOrWhiteSpace(note)
                => "Une livraison en cours et un motif sont nécessaires.",
            "cancel" when !supervisor || (c.Statut != "EnAttente" && !IsReady(c.Statut) && !IsInTransit(c.Statut) && c.Statut != "EchecLivraison")
                => "Annulation non autorisée dans cet état.",
            "cancel" when HasRecordedPayment(c)
                => "Cette commande comporte un paiement : un remboursement doit être traité séparément.",
            "return" when !supervisor || (c.Statut != "EchecLivraison" && c.Statut != "Annulee") || !c.RetourStockRequis || c.RetourStockConfirme || HasRecordedPayment(c)
                => "Retour de stock non autorisé pour cette commande.",
            "prepare" or "start" or "deliver" or "collect" or "remit" or "fail" or "cancel" or "return"
                => null,
            _ => "Opération inconnue."
        };
    }

    public static string? Apply(Commande c, User actor, string action, string? note, DateTime now)
    {
        var error = Validate(c, actor, action, note);
        if (error != null) return error;

        switch (action)
        {
            case "prepare":
                c.Statut = "EnPreparation";
                break;
            case "start":
                c.Statut = "Expediee";
                c.DateDebutLivraison = now;
                break;
            case "deliver":
                c.Statut = "Livree";
                c.DateLivraison = now;
                // Delivery alone never certifies collection of money.
                break;
            case "collect":
                c.StatutPaiement = "Paye";
                c.MethodePaiement = "SurPlace";
                c.PaiementEncaisse = true;
                c.MontantEncaisse = c.Total;
                c.DateEncaissement = now;
                c.EncaisseParId = actor.Id;
                c.EncaisseParNom = $"{actor.Prenom} {actor.Nom}".Trim();
                break;
            case "remit":
                c.DateRemiseFonds = now;
                c.RemiseConfirmeeParId = actor.Id;
                break;
            case "fail":
                c.Statut = "EchecLivraison";
                c.NoteLivraison = note!.Trim();
                c.RetourStockRequis = true;
                break;
            case "cancel":
                c.RetourStockRequis = c.Statut != "EnAttente";
                c.Statut = "Annulee";
                break;
            case "return":
                c.RetourStockEnCours = true;
                break;
        }
        c.HistoriqueLivraison.Add(new DeliveryEvent { DateUtc = now, Action = action, ActorId = actor.Id!,
            ActorName = $"{actor.Prenom} {actor.Nom}".Trim(), ActorRole = RolePermissions.NormalizeRoleForStorage(actor.Role),
            IsExceptional = RolePermissions.IsExceptionalOrderOperation(actor.Role, actor.Id, c, action), Note = note?.Trim() ?? "" });
        return null;
    }
}
