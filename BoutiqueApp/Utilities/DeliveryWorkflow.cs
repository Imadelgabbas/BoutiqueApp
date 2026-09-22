using BoutiqueApp.Models;

namespace BoutiqueApp.Utilities;

public static class DeliveryWorkflow
{
    public static bool IsReady(string state) => state is "Approuvee" or "Confirmée" or "Confirmee" or "EnPreparation";
    public static bool IsInTransit(string state) => state is "Expediee" or "LivraisonEnCours";
    public static bool HasRecordedPayment(Commande c) => c.DateEncaissement != null || c.StatutPaiement == "Paye" || c.PaiementEncaisse == true;
    public static string PaymentLabel(Commande c) => c.DateRemiseFonds != null ? "Fonds remis à l’administrateur"
        : c.DateEncaissement != null ? "Encaissé — fonds à remettre"
        : HasRecordedPayment(c) ? "Ancien paiement — à rapprocher" : "Non encaissé";

    public static string? Apply(Commande c, User actor, string action, string? note, DateTime now)
    {
        var supervisor = RolePermissions.CanSuperviseOrders(actor.Role);
        var assigned = RolePermissions.CanOperateAssignedDelivery(actor.Role, actor.Id, c);
        if (!actor.Actif) return "Votre compte n’est pas autorisé à effectuer cette opération.";
        if (c.RetourStockEnCours && action != "return") return "Le retour de stock doit être terminé avant toute autre opération.";
        switch (action)
        {
            case "prepare":
                if (!supervisor || !IsReady(c.Statut) || c.Statut == "EnPreparation") return "Préparation non autorisée dans cet état.";
                c.Statut = "EnPreparation";
                break;
            case "start":
                if (!assigned) return "Seul le livreur assigné peut démarrer cette livraison.";
                if (!IsReady(c.Statut) && c.Statut != "EchecLivraison") return "La commande ne peut pas partir en livraison.";
                if (c.RetourStockConfirme || string.IsNullOrWhiteSpace(c.LivreurId)) return "Un livreur doit être affecté et le stock doit rester réservé.";
                c.Statut = "Expediee";
                c.DateDebutLivraison = now;
                break;
            case "deliver":
                if (!assigned) return "Seul le livreur assigné peut confirmer la livraison.";
                if (!IsInTransit(c.Statut)) return "Seule une commande en livraison peut être déclarée livrée.";
                c.Statut = "Livree";
                c.DateLivraison = now;
                // Delivery alone never certifies collection of money.
                break;
            case "collect":
                if (!RolePermissions.CanRecordDeliveredPayment(actor.Role, actor.Id, c)) return "Vous n’avez pas accès à cet encaissement.";
                if (supervisor && string.IsNullOrWhiteSpace(note)) return "Un motif est obligatoire pour un encaissement administratif exceptionnel.";
                if (c.Statut != "Livree" || HasRecordedPayment(c)) return "Encaissement impossible ou déjà enregistré.";
                if (c.Total <= 0) return "Le montant de la commande doit être vérifié.";
                c.StatutPaiement = "Paye";
                c.MethodePaiement = "SurPlace";
                c.PaiementEncaisse = true;
                c.MontantEncaisse = c.Total;
                c.DateEncaissement = now;
                c.EncaisseParId = actor.Id;
                c.EncaisseParNom = $"{actor.Prenom} {actor.Nom}".Trim();
                break;
            case "remit":
                if (!supervisor || c.DateEncaissement == null || c.DateRemiseFonds != null) return "Remise des fonds impossible ou déjà confirmée.";
                c.DateRemiseFonds = now;
                c.RemiseConfirmeeParId = actor.Id;
                break;
            case "fail":
                if (!assigned) return "Seul le livreur assigné peut signaler l’échec de la livraison.";
                if (!IsInTransit(c.Statut) || string.IsNullOrWhiteSpace(note)) return "Une livraison en cours et un motif sont nécessaires.";
                c.Statut = "EchecLivraison";
                c.NoteLivraison = note.Trim();
                c.RetourStockRequis = true;
                break;
            case "cancel":
                if (!supervisor || (c.Statut != "EnAttente" && !IsReady(c.Statut) && !IsInTransit(c.Statut) && c.Statut != "EchecLivraison"))
                    return "Annulation non autorisée dans cet état.";
                if (HasRecordedPayment(c)) return "Cette commande comporte un paiement : un remboursement doit être traité séparément.";
                c.RetourStockRequis = c.Statut != "EnAttente";
                c.Statut = "Annulee";
                break;
            case "return":
                if (!supervisor || (c.Statut != "EchecLivraison" && c.Statut != "Annulee") || !c.RetourStockRequis || c.RetourStockConfirme || HasRecordedPayment(c))
                    return "Retour de stock non autorisé pour cette commande.";
                c.RetourStockEnCours = true;
                break;
            default: return "Opération inconnue.";
        }
        c.HistoriqueLivraison.Add(new DeliveryEvent { DateUtc = now, Action = action, ActorId = actor.Id!,
            ActorName = $"{actor.Prenom} {actor.Nom}".Trim(), ActorRole = RolePermissions.NormalizeRoleForStorage(actor.Role),
            IsExceptional = RolePermissions.IsExceptionalOrderOperation(actor.Role, actor.Id, c, action), Note = note?.Trim() ?? "" });
        return null;
    }
}
