using System.Reflection;
using BoutiqueApp.Controllers;
using BoutiqueApp.Models;
using BoutiqueApp.Services;
using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

int passed = 0;
const string orderId = "111111111111111111111111", courierId = "222222222222222222222222", adminId = "333333333333333333333333", otherId = "444444444444444444444444", superAdminId = "777777777777777777777777";
var courier = new User { Id = courierId, Role = "Livreur", Actif = true, Nom = "Courier", Prenom = "Test" };
var admin = new User { Id = adminId, Role = "Admin", Actif = true, Nom = "Admin", Prenom = "Test" };
var superAdmin = new User { Id = superAdminId, Role = "SuperAdmin", Actif = true, Nom = "Super", Prenom = "Admin" };
var other = new User { Id = otherId, Role = "Livreur", Actif = true };
var users = Stub.Make<IUserService>((m,a) => m.Name == "GetByIdAsync" ? Task.FromResult<User?>((string)a![0]! == courierId ? courier : (string)a[0]! == adminId ? admin : (string)a[0]! == superAdminId ? superAdmin : other) : throw new Exception(m.Name));
var appliedStock = new HashSet<string>();
bool stockFailure = false;
int returnedQuantity = 0;
var products = Stub.Make<IProduitService>((m,a) => {
    if (m.Name != "ReturnOrderStockAsync") throw new Exception(m.Name);
    if (stockFailure && ((string)a![4]!).EndsWith(":1")) return Task.FromResult(false);
    if (appliedStock.Add((string)a![4]!)) returnedQuantity += (int)a[3]!;
    return Task.FromResult(true);
});
var notifications = new RecordingNotifications();
Commande Fresh(string state = "Expediee") => new() { Id = orderId, UserId = otherId, LivreurId = courierId, Statut = state, Total = 300m, SousTotal = 280m, FraisLivraison = 20m, StatutPaiement = "NonPaye", Items = new() {
    new() { ProduitId = "555555555555555555555555", Quantite = 2 }, new() { ProduitId = "666666666666666666666666", Quantite = 1 } } };
void Check(string name, bool condition) { if (!condition) throw new Exception("FAIL: " + name); passed++; Console.WriteLine("PASS: " + name); }
Check("Email confirmation token decodes to 32 bytes", Convert.FromBase64String(TokenGenerator.GenerateEmailConfirmationToken()).Length == 32);
var previousCulture = System.Globalization.CultureInfo.CurrentCulture;
try
{
    System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("ar-MA");
    var codes = Enumerable.Range(0, 100).Select(_ => TokenGenerator.GenerateSixDigitCode());
    Check("Six-digit codes are ASCII under ar-MA", codes.All(code => code.Length == 6 && code.All(c => c >= '0' && c <= '9')));

}
finally
{
    System.Globalization.CultureInfo.CurrentCulture = previousCulture;
}
var pricingCart = new Panier
{
    Items =
    [
        new PanierItem { ProduitId = "product-1", NomProduit = "Produit test", Prix = 125m, Quantite = 2 }
    ]
};
var paidDeliverySettings = new Settings
{
    FraisLivraisonDefault = 50m,
    MontantMinLivraisonGratuite = 500m
};
var paidDeliveryPricing = CartPricingCalculator.Calculate(pricingCart, paidDeliverySettings);
Check("Cart pricing calculates the subtotal once", paidDeliveryPricing.SousTotal == 250m);
Check("Cart pricing applies configured delivery fees", paidDeliveryPricing.FraisLivraison == 50m);
Check("Cart pricing exposes the persisted order total", paidDeliveryPricing.Total == 300m);
Check("Cart pricing exposes the remaining free-delivery amount", paidDeliveryPricing.MontantRestantLivraison == 250m);
var checkoutPricing = new CheckoutViewModel { Panier = pricingCart, Pricing = paidDeliveryPricing };
Check("Checkout reads the shared cart pricing", checkoutPricing.SousTotal == 250m && checkoutPricing.FraisLivraison == 50m && checkoutPricing.Total == 300m);
var pricedOrder = new Commande();
paidDeliveryPricing.ApplyTo(pricedOrder);
Check("Saved order receives the shared cart pricing",
    pricedOrder.SousTotal == checkoutPricing.SousTotal
    && pricedOrder.FraisLivraison == checkoutPricing.FraisLivraison
    && pricedOrder.Total == checkoutPricing.Total);

var freeDeliverySettings = new Settings
{
    FraisLivraisonDefault = 50m,
    MontantMinLivraisonGratuite = 0m
};
var freeDeliveryPricing = CartPricingCalculator.Calculate(pricingCart, freeDeliverySettings);
Check("Cart pricing honors free delivery settings", freeDeliveryPricing.FraisLivraison == 0m);
Check("Cart, checkout and order total stay aligned", freeDeliveryPricing.Total == 250m && freeDeliveryPricing.SousTotal + freeDeliveryPricing.FraisLivraison == freeDeliveryPricing.Total);

var failedCollection = Fresh("EchecLivraison");
var cancelledCollection = Fresh("Annulee");
var activeCollection = Fresh("Expediee");
Check("Failed delivery amount to collect is zero", DeliveryWorkflow.AmountToCollect(failedCollection) == 0m && DeliveryWorkflow.PaymentLabel(failedCollection) == "Aucun encaissement requis");
Check("Cancelled order amount to collect is zero", DeliveryWorkflow.AmountToCollect(cancelledCollection) == 0m && DeliveryWorkflow.PaymentLabel(cancelledCollection) == "Aucun encaissement requis");
Check("Courier dashboard collection total excludes failed and cancelled orders", new[] { failedCollection, cancelledCollection, activeCollection }.Sum(DeliveryWorkflow.AmountToCollect) == activeCollection.Total);
Check("Courier notification links to courier details", NotificationRoutes.OrderDetails("Livreur", orderId, "/Notifications") == $"/Livreur/Details/{orderId}?returnUrl=%2FNotifications");
Check("Client notification keeps client order details", NotificationRoutes.OrderDetails("User", orderId, "/Notifications") == $"/Commandes/Details/{orderId}?returnUrl=%2FNotifications");
Check("Admin notification links to the accessible order management detail", NotificationRoutes.OrderDetails("Admin", orderId, "/Notifications") == $"/Commandes/Details/{orderId}?returnUrl=%2FNotifications");
Check("SuperAdmin notification links to the accessible order management detail", NotificationRoutes.OrderDetails("SuperAdmin", orderId, "/Notifications") == $"/Commandes/Details/{orderId}?returnUrl=%2FNotifications");
Check("Notification links reject an external return URL", NotificationRoutes.OrderDetails("Livreur", orderId, "https://example.test/phishing") == $"/Livreur/Details/{orderId}");
Check("Password rejects null", !SecurityRules.IsStrongPassword(null));
Check("Password rejects whitespace", !SecurityRules.IsStrongPassword("   "));
Check("Password rejects fewer than eight characters", !SecurityRules.IsStrongPassword("Aa1aaaa"));
Check("Password requires uppercase", !SecurityRules.IsStrongPassword("abcdefg1"));
Check("Password requires lowercase", !SecurityRules.IsStrongPassword("ABCDEFG1"));
Check("Password requires a digit", !SecurityRules.IsStrongPassword("Abcdefgh"));
Check("Password accepts the minimum valid length", SecurityRules.IsStrongPassword("Aa1aaaaa"));
var codeCreatedUtc = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
Check("No prior code has no cooldown", SecurityRules.GetCooldownRemainingSeconds(null, codeCreatedUtc) == 0);
Check("New code starts the cooldown", SecurityRules.GetCooldownRemainingSeconds(codeCreatedUtc, codeCreatedUtc) == 60);
Check("Partial second does not shorten cooldown", SecurityRules.GetCooldownRemainingSeconds(codeCreatedUtc, codeCreatedUtc.AddMilliseconds(500)) == 60);
Check("Cooldown has one second left at 59 seconds", SecurityRules.GetCooldownRemainingSeconds(codeCreatedUtc, codeCreatedUtc.AddSeconds(59)) == 1);
Check("Cooldown expires at 60 seconds", SecurityRules.GetCooldownRemainingSeconds(codeCreatedUtc, codeCreatedUtc.AddSeconds(60)) == 0);
Check("Expired cooldown never becomes negative", SecurityRules.GetCooldownRemainingSeconds(codeCreatedUtc, codeCreatedUtc.AddSeconds(90)) == 0);

var store = new MemoryStore(Fresh());
var service = new CashDeliveryService(store, users, products, notifications);
var managedCourier = new User { Id = courierId, Role = "Livreur" };
var managedAdmin = new User { Id = adminId, Role = "Admin" };
Check("Existing Admin user-management permission is preserved", RolePermissions.CanEditManagedUser("Admin", otherId, managedCourier));
Check("Admin still cannot manage another Admin", !RolePermissions.CanEditManagedUser("Admin", otherId, managedAdmin));
Check("SuperAdmin still supervises Admin accounts", RolePermissions.CanEditManagedUser("SuperAdmin", superAdminId, managedAdmin));
Check("No role can create another SuperAdmin through role change", !RolePermissions.CanChangeManagedRole("SuperAdmin", superAdminId, managedCourier, "SuperAdmin"));
var approvedForAdmin = Fresh("Approuvee");
Check("Admin UI allows preparation when workflow allows it", DeliveryWorkflow.CanApply(approvedForAdmin, admin, "prepare"));
Check("Admin UI allows cancellation when workflow allows it", DeliveryWorkflow.CanApply(approvedForAdmin, admin, "cancel"));
var preparingForAdmin = Fresh("EnPreparation");
Check("Admin UI hides repeated preparation", !DeliveryWorkflow.CanApply(preparingForAdmin, admin, "prepare"));
Check("Admin UI keeps cancellation while allowed", DeliveryWorkflow.CanApply(preparingForAdmin, admin, "cancel"));
var deliveredForAdmin = Fresh("Livree");
Check("Admin UI hides status actions for delivered orders",
    !DeliveryWorkflow.CanApply(deliveredForAdmin, admin, "prepare")
    && !DeliveryWorkflow.CanApply(deliveredForAdmin, admin, "cancel"));
var cancelledForAdmin = Fresh("Annulee");
Check("SuperAdmin UI hides status actions for cancelled orders",
    !DeliveryWorkflow.CanApply(cancelledForAdmin, superAdmin, "prepare")
    && !DeliveryWorkflow.CanApply(cancelledForAdmin, superAdmin, "cancel"));
var refusedForAdmin = Fresh("Refusee");
Check("Admin UI hides status actions for refused orders",
    !DeliveryWorkflow.CanApply(refusedForAdmin, admin, "prepare")
    && !DeliveryWorkflow.CanApply(refusedForAdmin, admin, "cancel"));
Check("Admin cannot bypass delivery confirmation", !(await service.ExecuteAsync(orderId, adminId, "deliver")).Success);
Check("SuperAdmin cannot bypass delivery confirmation", !(await service.ExecuteAsync(orderId, superAdminId, "deliver")).Success);
Check("Another courier cannot deliver", !(await service.ExecuteAsync(orderId, otherId, "deliver")).Success);
Check("Cannot collect before delivery", !(await service.ExecuteAsync(orderId, courierId, "collect")).Success);
Check("Assigned courier can deliver", (await service.ExecuteAsync(orderId, courierId, "deliver")).Success);
Check("Delivery never implies payment", store.Current.StatutPaiement == "NonPaye" && store.Current.DateEncaissement == null);
Check("Successful delivery notifies the client", notifications.CountByTitle("Commande livrée") == 1);
Check("Duplicate delivery rejected", !(await service.ExecuteAsync(orderId, courierId, "deliver")).Success);
Check("Rejected duplicate delivery creates no notification", notifications.CountByTitle("Commande livrée") == 1);
Check("Cannot remit before collection", !(await service.ExecuteAsync(orderId, adminId, "remit")).Success);
var concurrent = await Task.WhenAll(service.ExecuteAsync(orderId, courierId, "collect"), service.ExecuteAsync(orderId, courierId, "collect"));
Check("Concurrent collections record money once", concurrent.Count(r => r.Success) == 1 && store.Current.MontantEncaisse == 300m && store.Current.HistoriqueLivraison.Count(e => e.Action == "collect") == 1);
Check("Collection updates order payment", store.Current.StatutPaiement == "Paye" && store.Current.EncaisseParId == courierId);
Check("Confirmed cash collection notifies the client once", notifications.CountByTitle("Paiement reçu") == 1);
Check("Payment notification contains the collected amount", notifications.Created.Single(item => item.Title == "Paiement reçu").Message.Contains("votre paiement de 300,00 DH a bien été enregistré."));
Check("Courier cannot receive funds as administrator", !(await service.ExecuteAsync(orderId, courierId, "remit")).Success);
var clientNotificationCountBeforeRemittance = notifications.Created.Count;
Check("Admin confirms funds received", (await service.ExecuteAsync(orderId, adminId, "remit")).Success);
Check("Admin remittance creates no client notification", notifications.Created.Count == clientNotificationCountBeforeRemittance);
Check("Duplicate remittance rejected", !(await service.ExecuteAsync(orderId, adminId, "remit")).Success);
Check("Recorded amount and history preserved", store.Current.MontantEncaisse == 300m && store.Current.HistoriqueLivraison.Count == 3 && store.Current.DateRemiseFonds != null);
Check("Delivery history records actor roles", store.Current.HistoriqueLivraison.All(e => !string.IsNullOrWhiteSpace(e.ActorRole)));
Check("Paid delivery cannot be cancelled", !(await service.ExecuteAsync(orderId, adminId, "cancel")).Success);
store.Current = Fresh("Livree");
Check("Administrative collection requires a reason", !(await service.ExecuteAsync(orderId, adminId, "collect")).Success);
Check("Authorized Admin exceptional collection is traced", (await service.ExecuteAsync(orderId, adminId, "collect", "Livreur indisponible, fonds remis au comptoir")).Success
    && store.Current.HistoriqueLivraison.Single(e => e.Action == "collect") is { IsExceptional: true, ActorRole: "Admin" } adminCollection
    && adminCollection.Note.Contains("Livreur indisponible"));
store.Current = Fresh("Livree");
Check("Authorized SuperAdmin exceptional collection is traced", (await service.ExecuteAsync(orderId, superAdminId, "collect", "Contrôle exceptionnel documenté")).Success
    && store.Current.HistoriqueLivraison.Single(e => e.Action == "collect") is { IsExceptional: true, ActorRole: "SuperAdmin" });
store.Current = Fresh();
courier.Actif = false;
Check("Suspended courier rejected by service", !(await service.ExecuteAsync(orderId, courierId, "deliver")).Success);
courier.Actif = true;
Check("Failure requires reason", !(await service.ExecuteAsync(orderId, courierId, "fail", " ")).Success);
Check("Failed delivery recorded", (await service.ExecuteAsync(orderId, courierId, "fail", "Client absent")).Success);
Check("Failed delivery requires no collection", DeliveryWorkflow.AmountToCollect(store.Current) == 0m && DeliveryWorkflow.PaymentLabel(store.Current) == "Aucun encaissement requis");
Check("Failure does not return stock", returnedQuantity == 0 && store.Current.RetourStockRequis);
Check("Failed delivery notifies the client", notifications.CountByTitle("Échec de livraison") == 1);
Check("Courier cannot return inventory", !(await service.ExecuteAsync(orderId, courierId, "return")).Success);
stockFailure = true;
Check("Partial physical return remains resumable", !(await service.ExecuteAsync(orderId, adminId, "return")).Success && store.Current.RetourStockEnCours && returnedQuantity == 2);
Check("Incomplete return creates no cancellation notification", notifications.CountByTitle("Commande annulée") == 0);
Check("Cannot restart delivery during stock return", !(await service.ExecuteAsync(orderId, courierId, "start")).Success);
stockFailure = false;
Check("Retry completes return without duplicating stock", (await service.ExecuteAsync(orderId, adminId, "return")).Success && returnedQuantity == 3 && store.Current.RetourStockConfirme && store.Current.Statut == "Annulee");
Check("Completed physical return notifies the client", notifications.CountByTitle("Commande annulée") == 1);
Check("Returned order is cancelled and requires no collection", store.Current.Statut == "Annulee" && DeliveryWorkflow.AmountToCollect(store.Current) == 0m);
Check("Cancellation notification clearly mentions the physical return", notifications.Created.Single(item => item.Title == "Commande annulée").Message.Contains("retour physique") && notifications.Created.Single(item => item.Title == "Commande annulée").Message.Contains("annulée"));
Check("Stock return history records the administrator role", store.Current.HistoriqueLivraison.Last().Action == "returned" && store.Current.HistoriqueLivraison.Last().ActorRole == "Admin");
Check("Repeated completed return rejected", !(await service.ExecuteAsync(orderId, adminId, "return")).Success && returnedQuantity == 3);
store.Current = Fresh("EnAttente");
Check("Pending cancellation does not require stock return", (await service.ExecuteAsync(orderId, adminId, "cancel")).Success && !store.Current.RetourStockRequis);
store.Current = Fresh("Approuvee");
Check("Confirmed cancellation keeps stock until physical check", (await service.ExecuteAsync(orderId, adminId, "cancel")).Success && store.Current.RetourStockRequis && returnedQuantity == 3);
store.Current = Fresh("Approuvee");
Check("Assigned courier can start delivery", (await service.ExecuteAsync(orderId, courierId, "start")).Success);
Check("Delivery departure notifies the client", notifications.CountByTitle("Commande en livraison") == 1);
Check("Duplicate departure rejected", !(await service.ExecuteAsync(orderId, courierId, "start")).Success);
Check("Rejected duplicate departure creates no notification", notifications.CountByTitle("Commande en livraison") == 1);
store.Current = Fresh("Approuvee");
Check("SuperAdmin keeps order supervision", (await service.ExecuteAsync(orderId, superAdminId, "prepare")).Success && store.Current.Statut == "EnPreparation");
Check("SuperAdmin cannot start the assigned courier route", !(await service.ExecuteAsync(orderId, superAdminId, "start")).Success);
store.Current = Fresh("Livree"); store.Current.StatutPaiement = "Paye";
Check("Legacy paid order cannot be collected again", !(await service.ExecuteAsync(orderId, courierId, "collect")).Success);
Check("Legacy payment not treated as funds received", store.Current.DateRemiseFonds == null && DeliveryWorkflow.PaymentLabel(store.Current).Contains("rapprocher"));
Check("Invalid identifiers rejected", !(await service.ExecuteAsync("bad", adminId, "remit")).Success);
var paymentController = new PaiementController(Stub.Make<ICommandeService>((m,a) => Task.FromResult<Commande?>(Fresh())), Stub.Make<IPaiementService>((m,a) => throw new Exception("Unexpected payment write")), service);
Check("Card GET disabled", paymentController.PayOnline() is NotFoundResult);
Check("Card POST disabled", paymentController.ProcessOnlinePayment() is NotFoundResult);
Check("Legacy confirmation POST disabled", paymentController.ConfirmSurPlace() is NotFoundResult);
var ctx = new DefaultHttpContext { Session = new MemorySession() }; ctx.Session.SetString("UserId", courierId);
paymentController.ControllerContext = new ControllerContext { HttpContext = ctx };
Check("Client cannot select cash for another user's order", await paymentController.PaySurPlace(orderId) is ForbidResult);

var courierDetailsOrder = Fresh("Approuvee");
var courierDetailsCommandes = Stub.Make<ICommandeService>((method, args) =>
    method.Name == "GetByIdAsync" ? Task.FromResult<Commande?>(courierDetailsOrder) : throw new Exception(method.Name));
var courierDetailsController = new LivreurController(
    courierDetailsCommandes,
    Stub.Make<ICashDeliveryService>((method, args) => throw new Exception(method.Name)));
var courierDetailsContext = new DefaultHttpContext { Session = new MemorySession() };
courierDetailsContext.Session.SetString("UserId", courierId);
courierDetailsContext.Session.SetString("UserRole", "Livreur");
courierDetailsController.ControllerContext = new ControllerContext { HttpContext = courierDetailsContext };
var ownDeliveryDetails = await courierDetailsController.Details(orderId) as ViewResult;
Check("Assigned courier can open dedicated delivery details", ownDeliveryDetails?.Model == courierDetailsOrder);
courierDetailsContext.Session.SetString("UserId", otherId);
Check("Courier cannot open an order assigned to another courier", await courierDetailsController.Details(orderId) is ForbidResult);
var assignmentOrder = Fresh("Approuvee");
assignmentOrder.NumeroCommande = "CMD-ASSIGNMENT-TEST";
assignmentOrder.LivreurId = null;
assignmentOrder.LivreurNom = null;
assignmentOrder.DateAssignationLivreur = null;
var assignmentCount = 0;
var assignmentLogCount = 0;
var assignmentCommandes = Stub.Make<ICommandeService>((method, args) =>
{
    if (method.Name == "GetByIdAsync") return Task.FromResult<Commande?>(assignmentOrder);
    if (method.Name == "AssignLivreurAsync")
    {
        assignmentCount++;
        assignmentOrder.LivreurId = (string)args![1]!;
        assignmentOrder.LivreurNom = (string)args[2]!;
        assignmentOrder.DateAssignationLivreur = DateTime.UtcNow;
        assignmentOrder.VersionSuivi++;
        return Task.FromResult(true);
    }
    throw new Exception(method.Name);
});
var assignmentLogs = Stub.Make<ILogService>((method, args) =>
{
    if (method.Name != "CreateAsync") throw new Exception(method.Name);
    assignmentLogCount++;
    return Task.FromResult((Log)args![0]!);
});
var assignmentController = new CommandesController(
    Stub.Make<ICashDeliveryService>((method, args) => throw new Exception(method.Name)),
    assignmentCommandes,
    Stub.Make<IPanierService>((method, args) => throw new Exception(method.Name)),
    users,
    products,
    assignmentLogs,
    Stub.Make<IPaiementService>((method, args) => throw new Exception(method.Name)),
    Stub.Make<ISettingsService>((method, args) => throw new Exception(method.Name)),
    notifications);
var assignmentContext = new DefaultHttpContext { Session = new MemorySession() };
assignmentContext.Session.SetString("UserId", adminId);
assignmentContext.Session.SetString("UserRole", "Admin");
assignmentContext.Session.SetString("UserEmail", "admin@test.local");
assignmentController.ControllerContext = new ControllerContext { HttpContext = assignmentContext };
assignmentController.TempData = new TempDataDictionary(assignmentContext, new MemoryTempDataProvider());
await assignmentController.AssignLivreur(orderId, courierId, null);
Check("Assigning an order notifies the selected courier", assignmentCount == 1 && notifications.CountByTitle("Nouvelle livraison assignée") == 1 && notifications.Created.Last().UserId == courierId);
await assignmentController.AssignLivreur(orderId, courierId, null);
Check("Repeated identical assignment creates no duplicate", assignmentCount == 1 && assignmentLogCount == 1 && notifications.CountByTitle("Nouvelle livraison assignée") == 1);

var serializer = BsonSerializer.SerializerRegistry.GetSerializer<Commande>();
var filter = DeliveryOrderStore.MatchOriginal(Fresh()).Render(new RenderArgs<Commande>(serializer, BsonSerializer.SerializerRegistry)).ToJson();
Check("Mongo filter checks version, assignment, payment and amount", filter.Contains("versionSuivi") && filter.Contains("livreurId") && filter.Contains("statutPaiement") && filter.Contains("total") && filter.Contains("$exists"));

// The dashboard is a read-only projection; overlapping work queues must not inflate unique-order counts.
var dashboardTime = new DateTime(2026, 10, 17, 10, 0, 0, DateTimeKind.Utc);
var dashboardPending = Fresh("EnAttente");
var dashboardUnassigned = Fresh("Approuvee"); dashboardUnassigned.LivreurId = null;
var dashboardFailed = Fresh("EchecLivraison"); dashboardFailed.RetourStockRequis = true;
var dashboardReturn = Fresh("Annulee"); dashboardReturn.RetourStockRequis = true;
var dashboardHeld = Fresh("Livree"); dashboardHeld.DateEncaissement = dashboardTime; dashboardHeld.MontantEncaisse = 100m;
var dashboardReceived = Fresh("Livree"); dashboardReceived.DateEncaissement = dashboardTime; dashboardReceived.DateRemiseFonds = dashboardTime; dashboardReceived.MontantEncaisse = 200m;
var dashboardUnpaid = Fresh("Livree");
var dashboardLegacy = Fresh("Livree"); dashboardLegacy.StatutPaiement = "Paye"; dashboardLegacy.MontantEncaisse = 999m;
var dashboardOrders = new[] { dashboardPending, dashboardUnassigned, dashboardFailed, dashboardReturn, dashboardHeld, dashboardReceived, dashboardUnpaid, dashboardLegacy };
var dashboardBefore = dashboardOrders.Select(c => c.ToBsonDocument().ToJson()).ToArray();
var dashboardProducts = Enumerable.Range(0, 12).Select(i => new Produit { Nom = "Stock " + i, Stock = 1, Actif = true }).Concat(new[] { new Produit { Stock = 0, Actif = true }, new Produit { Stock = 0, Actif = false } }).ToArray();
var dashboardTickets = new[] { new SupportTicket { Sujet = "Résolu", Statut = "Resolu" }, new SupportTicket { Sujet = "Urgent", Statut = "Ouvert", Priorite = "Urgente" }, new SupportTicket { Sujet = "En cours", Statut = "EnCours" } };
var dashboardMessages = new[] { new ContactMessage { Lu = true }, new ContactMessage { Lu = false } };
var dashboardModel = BoutiqueApp.ViewModels.AdminDashboardViewModel.Create(dashboardOrders, dashboardProducts, new[] { admin, courier }, dashboardTickets, dashboardMessages, admin, dashboardTime);
Check("Admin dashboard counts pending and assignment queues from actual orders", dashboardModel.Queues.Single(q => q.Key == "pending").Count == 1 && dashboardModel.Queues.Single(q => q.Key == "assign").Count == 1);
Check("Failed delivery appears in incident and eligible physical-return queues", dashboardModel.Queues.Single(q => q.Key == "incidents").Count == 1 && dashboardModel.Queues.Single(q => q.Key == "returns").Count == 2);
Check("Overlapping dashboard queues do not duplicate priority rows", dashboardModel.PriorityOrders.Count == 6);
Check("Dashboard separates received funds from client collections", dashboardModel.Collected == 300m && dashboardModel.Received == 200m && dashboardModel.AwaitingRemittance == 100m);
Check("Legacy payments are flagged and excluded from documented finance totals", dashboardModel.LegacyPayments == 1 && dashboardModel.Queues.Single(q => q.Key == "collect").Count == 1);
Check("Remitted funds and paid legacy orders are not offered as pending collection", dashboardModel.SelectOrders("funds").Single().Order == dashboardHeld && dashboardModel.SelectOrders("collect").Single().Order == dashboardUnpaid);
Check("Dashboard stock counters are not capped by the visible preview", dashboardModel.LowStockCount == 12 && dashboardModel.OutOfStockCount == 2 && dashboardModel.StockAlerts.Count == 14);
Check("Resolved tickets and read messages are excluded from actionable dashboard feeds", dashboardModel.OpenTickets.Count == 2 && dashboardModel.OpenTickets[0].Sujet == "Urgent" && dashboardModel.UnreadMessages.Count == 1);
Check("Recent dashboard view preserves completed orders", dashboardModel.SelectOrders("recent").Count() == dashboardOrders.Length);
Check("Dashboard prioritizes required returns without applying them", dashboardModel.PriorityOrders[0].Kind == "returns" && !dashboardReturn.RetourStockConfirme);
Check("Dashboard creation does not mutate order records", dashboardOrders.Select(c => c.ToBsonDocument().ToJson()).SequenceEqual(dashboardBefore));
var superDashboard = BoutiqueApp.ViewModels.AdminDashboardViewModel.Create(dashboardOrders, dashboardProducts, new[] { superAdmin, courier }, dashboardTickets, dashboardMessages, superAdmin, dashboardTime);
Check("SuperAdmin retains the same authorized operational supervision queues", superDashboard.Queues.SequenceEqual(dashboardModel.Queues));
var orphanRemittance = Fresh("Livree"); orphanRemittance.DateRemiseFonds = dashboardTime;
var inconsistentDashboard = BoutiqueApp.ViewModels.AdminDashboardViewModel.Create(new[] { orphanRemittance }, Array.Empty<Produit>(), Array.Empty<User>(), Array.Empty<SupportTicket>(), Array.Empty<ContactMessage>(), admin, dashboardTime);
Check("Remittance without collection is reported without fabricating money", inconsistentDashboard.InconsistentRemittances == 1 && inconsistentDashboard.Collected == 0m && inconsistentDashboard.Received == 0m);
Check("Dashboard snapshot has an explicit timestamp", dashboardModel.SnapshotUtc == dashboardTime);
// Vérifications des droits d'administration et de livraison.
var ownerAccount = new User { Id = superAdminId, Role = "SuperAdmin" };
var legacyAccount = new User { Id = otherId, Role = "Client" };
Check("Legacy client maps to User", RolePermissions.NormalizeRoleForStorage("Client") == "User");
Check("No anonymous admin access", !RolePermissions.CanAccessAdmin(null));
foreach (var role in new[] { "Support", "Livreur", "User", "Client" })
    Check($"Cannot manage clients as {role}", !RolePermissions.CanEditManagedUser(role, courierId, legacyAccount));
Check("No admin self edit", !RolePermissions.CanEditManagedUser("Admin", adminId, admin));
Check("No owner self deletion", !RolePermissions.CanDeleteManagedUser("SuperAdmin", superAdminId, ownerAccount, 2));
Check("No deletion of last owner", !RolePermissions.CanDeleteManagedUser("SuperAdmin", adminId, ownerAccount, 1));
Check("No disabling last owner", !RolePermissions.CanToggleUserActive("SuperAdmin", adminId, ownerAccount, 1));
Check("Admin cannot disable owner", !RolePermissions.CanToggleUserActive("Admin", adminId, ownerAccount, 2));
Check("Missing account cannot be deleted", !RolePermissions.CanDeleteManagedUser("SuperAdmin", superAdminId, null, 2));
Check("Admin may assign a courier", RolePermissions.CanChangeManagedRole("Admin", adminId, legacyAccount, "Livreur"));
Check("Admin cannot grant admin access", !RolePermissions.CanChangeManagedRole("Admin", adminId, legacyAccount, "Admin"));
Check("Owner may grant admin access", RolePermissions.CanChangeManagedRole("SuperAdmin", superAdminId, legacyAccount, "Admin"));
Check("Cannot demote an owner", !RolePermissions.CanChangeManagedRole("SuperAdmin", adminId, ownerAccount, "User"));
Check("Legacy role change is a no-op", !RolePermissions.CanChangeManagedRole("Admin", adminId, legacyAccount, "User"));
Check("Missing delivery denied", !RolePermissions.CanOperateAssignedDelivery("Livreur", courierId, null));
Check("Missing actor denied", !RolePermissions.CanOperateAssignedDelivery("Livreur", null, Fresh()));
Check("Other courier denied", !RolePermissions.CanOperateAssignedDelivery("Livreur", otherId, Fresh()));

Check("Missing image list", ImageUrlParser.Parse((IEnumerable<string>?)null).Count == 0);
Check("Ignore unsupported value", ImageUrlParser.Parse((object)42).Count == 0);
Check("Catalog image separators", ImageUrlParser.Parse((object)"a, b;;\r\nc").SequenceEqual(new[] { "a", "b", "c" }));
Check("Preserve image order", ImageUrlParser.Parse((object)new[] { "a;b", "  ", "c" }).SequenceEqual(new[] { "a", "b", "c" }));

Console.WriteLine($"{passed} regression checks passed. In-memory services; no production database used.");

public class MemoryStore(Commande initial) : IDeliveryOrderStore
{
    readonly object gate = new();
    public Commande Current = initial;
    static Commande Copy(Commande c) => BsonSerializer.Deserialize<Commande>(c.ToBson());
    public async Task<Commande?> GetAsync(string id) { await Task.Yield(); lock(gate) return Copy(Current); }
    public Task<bool> SaveAsync(Commande original, Commande updated)
    {
        lock(gate) {
            if (Current.VersionSuivi != original.VersionSuivi || Current.Statut != original.Statut || Current.StatutPaiement != original.StatutPaiement || Current.Total != original.Total || Current.LivreurId != original.LivreurId) return Task.FromResult(false);
            updated.VersionSuivi = original.VersionSuivi + 1; Current = Copy(updated); return Task.FromResult(true);
        }
    }
}
public class Stub : DispatchProxy
{
    public Func<MethodInfo,object?[]?,object?> Handler = null!;
    protected override object? Invoke(MethodInfo? method,object?[]? args) => Handler(method!,args);
    public static T Make<T>(Func<MethodInfo,object?[]?,object?> handler) where T:class { var p=Create<T,Stub>(); ((Stub)(object)p).Handler=handler; return p; }
}
public class MemorySession : ISession
{
    readonly Dictionary<string,byte[]> data = new();
    public bool IsAvailable => true;
    public string Id => "test";
    public IEnumerable<string> Keys => data.Keys;
    public void Clear() => data.Clear();
    public Task CommitAsync(CancellationToken c=default) => Task.CompletedTask;
    public Task LoadAsync(CancellationToken c=default) => Task.CompletedTask;
    public void Remove(string key) => data.Remove(key);
    public void Set(string key,byte[] value) => data[key]=value;
    public bool TryGetValue(string key,out byte[] value) => data.TryGetValue(key,out value!);
}

public class RecordingNotifications : INotificationService
{
    readonly HashSet<string> eventKeys = new(StringComparer.Ordinal);
    public List<(string UserId, string EventKey, string Title, string Message)> Created { get; } = new();

    public int CountByTitle(string title) => Created.Count(item => item.Title == title);

    public Task CreateForUserOnceAsync(string userId, string eventKey, string titre, string message, Commande? commande = null)
    {
        if (eventKeys.Add($"{userId}:{eventKey}"))
        {
            Created.Add((userId, eventKey, titre, message));
        }
        return Task.CompletedTask;
    }

    public Task CreateForUserAsync(string userId, string titre, string message, Commande? commande = null)
        => Task.CompletedTask;

    public Task CreateForAdminAsync(string titre, string message, Commande? commande = null)
        => Task.CompletedTask;

    public Task<List<Notification>> GetForUserAsync(string userId, bool includeRead = true)
        => Task.FromResult(new List<Notification>());

    public Task<List<Notification>> GetForAdminAsync(bool includeRead = true)
        => Task.FromResult(new List<Notification>());

    public Task<int> CountUnreadForUserAsync(string userId)
        => Task.FromResult(0);

    public Task<int> CountUnreadForAdminAsync()
        => Task.FromResult(0);

    public Task MarkAsReadAsync(string id, string? userId, bool isAdmin)
        => Task.CompletedTask;

    public Task MarkAllAsReadAsync(string? userId, bool isAdmin)
        => Task.CompletedTask;
}

public class MemoryTempDataProvider : ITempDataProvider
{
    public IDictionary<string, object> LoadTempData(HttpContext context)
        => new Dictionary<string, object>();

    public void SaveTempData(HttpContext context, IDictionary<string, object> values)
    {
    }
}
