using BoutiqueApp.Models;
using BoutiqueApp.Utilities;

namespace BoutiqueApp.ViewModels;

// Read-only presentation of existing records. No workflow transition is performed here.
public sealed class AdminDashboardViewModel
{
    public IReadOnlyList<Commande> Orders { get; private init; } = [];
    public IReadOnlyList<Produit> StockAlerts { get; private init; } = [];
    public IReadOnlyList<SupportTicket> OpenTickets { get; private init; } = [];
    public IReadOnlyList<ContactMessage> UnreadMessages { get; private init; } = [];
    public IReadOnlyList<AdminOrderRow> PriorityOrders { get; private init; } = [];
    public IReadOnlyList<AdminQueue> Queues { get; private init; } = [];
    public decimal Collected { get; private init; }
    public decimal AwaitingRemittance { get; private init; }
    public decimal Received { get; private init; }
    public int LegacyPayments { get; private init; }
    public int InconsistentRemittances { get; private init; }
    public int LowStockCount { get; private init; }
    public int OutOfStockCount { get; private init; }
    public int ActiveProducts { get; private init; }
    public int InactiveProducts { get; private init; }
    public int Clients { get; private init; }
    public int ActiveCouriers { get; private init; }
    public DateTime SnapshotUtc { get; private init; }

    public IEnumerable<AdminOrderRow> SelectOrders(string queue) => queue == "recent"
        ? Orders.OrderByDescending(c => c.DateCommande).Select(c => Row(c, "recent", "Consulter"))
        : PriorityOrders.Where(row => queue == "all" || row.Categories.Contains(queue));

    public static AdminDashboardViewModel Create(IEnumerable<Commande> orders, IEnumerable<Produit> products,
        IEnumerable<User> users, IEnumerable<SupportTicket> tickets, IEnumerable<ContactMessage> messages,
        User actor, DateTime snapshotUtc)
    {
        var allOrders = orders.ToList();
        var allProducts = products.ToList();
        var allUsers = users.ToList();
        var rows = new List<AdminOrderRow>();
        foreach (var order in allOrders)
        {
            var categories = new List<string>();
            if (DeliveryWorkflow.CanApply(order, actor, "return")) categories.Add("returns");
            if (order.Statut == "EchecLivraison") categories.Add("incidents");
            if (order.Statut == "EnAttente") categories.Add("pending");
            if (DeliveryWorkflow.CanApply(order, actor, "remit")) categories.Add("funds");
            // This is a navigation link to the existing exceptional-collection form, which still requires a reason.
            if (DeliveryWorkflow.CanApply(order, actor, "collect", "Motif requis dans le formulaire")) categories.Add("collect");
            if (DeliveryWorkflow.IsReady(order.Statut) && string.IsNullOrWhiteSpace(order.LivreurId)) categories.Add("assign");
            if (categories.Count == 0) continue;
            var key = categories[0];
            var action = key switch
            {
                "returns" => "Examiner le retour", "incidents" => "Examiner l’incident",
                "pending" => "Examiner la commande", "funds" => "Vérifier les fonds",
                "collect" => "Examiner l’encaissement", "assign" => "Affecter un livreur", _ => "Consulter"
            };
            rows.Add(Row(order, key, action) with { Categories = categories });
        }
        var queueDefinitions = new[]
        {
            new AdminQueue("pending", "À valider", "Examiner les nouvelles commandes", "bi-check2-square", 0),
            new AdminQueue("assign", "À affecter", "Commandes prêtes sans livreur", "bi-person-plus", 0),
            new AdminQueue("incidents", "Échecs de livraison", "Examiner la suite à donner", "bi-exclamation-circle", 0),
            new AdminQueue("returns", "Retours à vérifier", "Réception physique à confirmer", "bi-box-arrow-in-down", 0),
            new AdminQueue("funds", "Fonds à réceptionner", "Vérifier la remise du livreur", "bi-wallet2", 0),
            new AdminQueue("collect", "Encaissements à examiner", "Livrées sans paiement enregistré", "bi-cash-coin", 0)
        };
        var collectedOrders = allOrders.Where(c => c.DateEncaissement != null).ToList();
        return new AdminDashboardViewModel
        {
            Orders = allOrders,
            PriorityOrders = rows.OrderBy(r => Array.IndexOf(new[] { "returns", "incidents", "pending", "funds", "collect", "assign" }, r.Kind))
                .ThenBy(r => r.Order.DateCommande).ToList(),
            Queues = queueDefinitions.Select(q => q with { Count = rows.Count(r => r.Categories.Contains(q.Key)) }).ToList(),
            Collected = collectedOrders.Sum(c => c.MontantEncaisse),
            AwaitingRemittance = collectedOrders.Where(c => c.DateRemiseFonds == null).Sum(c => c.MontantEncaisse),
            Received = collectedOrders.Where(c => c.DateRemiseFonds != null).Sum(c => c.MontantEncaisse),
            LegacyPayments = allOrders.Count(c => DeliveryWorkflow.HasRecordedPayment(c) && c.DateEncaissement == null),
            InconsistentRemittances = allOrders.Count(c => c.DateRemiseFonds != null && c.DateEncaissement == null),
            StockAlerts = allProducts.Where(p => p.StockTotal <= 3).OrderBy(p => p.StockTotal).ThenBy(p => p.Nom).ToList(),
            LowStockCount = allProducts.Count(p => p.StockTotal > 0 && p.StockTotal <= 3),
            OutOfStockCount = allProducts.Count(p => p.EstEpuise),
            ActiveProducts = allProducts.Count(p => p.Actif), InactiveProducts = allProducts.Count(p => !p.Actif),
            Clients = allUsers.Count(u => RolePermissions.IsStandardUser(u.Role)),
            ActiveCouriers = allUsers.Count(u => u.Actif && RolePermissions.IsLivreur(u.Role)),
            OpenTickets = tickets.Where(t => t.Statut is "Ouvert" or "EnCours")
                .OrderBy(t => t.Priorite == "Urgente" ? 0 : t.Priorite == "Haute" ? 1 : 2).ThenBy(t => t.DateCreation).ToList(),
            UnreadMessages = messages.Where(m => !m.Lu).OrderBy(m => m.DateCreation).ToList(),
            SnapshotUtc = snapshotUtc
        };
    }

    private static AdminOrderRow Row(Commande order, string kind, string action) => new(order, kind, action, []);
}

public sealed record AdminQueue(string Key, string Label, string Description, string Icon, int Count);
public sealed record AdminOrderRow(Commande Order, string Kind, string Action, IReadOnlyList<string> Categories);
