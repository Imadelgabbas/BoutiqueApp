using System.Reflection;
using BoutiqueApp.Controllers;
using BoutiqueApp.Models;
using BoutiqueApp.Services;
using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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
Commande Fresh(string state = "Expediee") => new() { Id = orderId, UserId = otherId, LivreurId = courierId, Statut = state, Total = 300m, SousTotal = 280m, FraisLivraison = 20m, StatutPaiement = "NonPaye", Items = new() {
    new() { ProduitId = "555555555555555555555555", Quantite = 2 }, new() { ProduitId = "666666666666666666666666", Quantite = 1 } } };
void Check(string name, bool condition) { if (!condition) throw new Exception("FAIL: " + name); passed++; Console.WriteLine("PASS: " + name); }
var store = new MemoryStore(Fresh());
var service = new CashDeliveryService(store, users, products);
var managedCourier = new User { Id = courierId, Role = "Livreur" };
var managedAdmin = new User { Id = adminId, Role = "Admin" };
Check("Existing Admin user-management permission is preserved", RolePermissions.CanEditManagedUser("Admin", otherId, managedCourier));
Check("Admin still cannot manage another Admin", !RolePermissions.CanEditManagedUser("Admin", otherId, managedAdmin));
Check("SuperAdmin still supervises Admin accounts", RolePermissions.CanEditManagedUser("SuperAdmin", superAdminId, managedAdmin));
Check("No role can create another SuperAdmin through role change", !RolePermissions.CanChangeManagedRole("SuperAdmin", superAdminId, managedCourier, "SuperAdmin"));
Check("Admin cannot bypass delivery confirmation", !(await service.ExecuteAsync(orderId, adminId, "deliver")).Success);
Check("SuperAdmin cannot bypass delivery confirmation", !(await service.ExecuteAsync(orderId, superAdminId, "deliver")).Success);
Check("Another courier cannot deliver", !(await service.ExecuteAsync(orderId, otherId, "deliver")).Success);
Check("Cannot collect before delivery", !(await service.ExecuteAsync(orderId, courierId, "collect")).Success);
Check("Assigned courier can deliver", (await service.ExecuteAsync(orderId, courierId, "deliver")).Success);
Check("Delivery never implies payment", store.Current.StatutPaiement == "NonPaye" && store.Current.DateEncaissement == null);
Check("Duplicate delivery rejected", !(await service.ExecuteAsync(orderId, courierId, "deliver")).Success);
Check("Cannot remit before collection", !(await service.ExecuteAsync(orderId, adminId, "remit")).Success);
var concurrent = await Task.WhenAll(service.ExecuteAsync(orderId, courierId, "collect"), service.ExecuteAsync(orderId, courierId, "collect"));
Check("Concurrent collections record money once", concurrent.Count(r => r.Success) == 1 && store.Current.MontantEncaisse == 300m && store.Current.HistoriqueLivraison.Count(e => e.Action == "collect") == 1);
Check("Collection updates order payment", store.Current.StatutPaiement == "Paye" && store.Current.EncaisseParId == courierId);
Check("Courier cannot receive funds as administrator", !(await service.ExecuteAsync(orderId, courierId, "remit")).Success);
Check("Admin confirms funds received", (await service.ExecuteAsync(orderId, adminId, "remit")).Success);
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
Check("Failure does not return stock", returnedQuantity == 0 && store.Current.RetourStockRequis);
Check("Courier cannot return inventory", !(await service.ExecuteAsync(orderId, courierId, "return")).Success);
stockFailure = true;
Check("Partial physical return remains resumable", !(await service.ExecuteAsync(orderId, adminId, "return")).Success && store.Current.RetourStockEnCours && returnedQuantity == 2);
Check("Cannot restart delivery during stock return", !(await service.ExecuteAsync(orderId, courierId, "start")).Success);
stockFailure = false;
Check("Retry completes return without duplicating stock", (await service.ExecuteAsync(orderId, adminId, "return")).Success && returnedQuantity == 3 && store.Current.RetourStockConfirme && store.Current.Statut == "Annulee");
Check("Stock return history records the administrator role", store.Current.HistoriqueLivraison.Last().Action == "returned" && store.Current.HistoriqueLivraison.Last().ActorRole == "Admin");
Check("Repeated completed return rejected", !(await service.ExecuteAsync(orderId, adminId, "return")).Success && returnedQuantity == 3);
store.Current = Fresh("EnAttente");
Check("Pending cancellation does not require stock return", (await service.ExecuteAsync(orderId, adminId, "cancel")).Success && !store.Current.RetourStockRequis);
store.Current = Fresh("Approuvee");
Check("Confirmed cancellation keeps stock until physical check", (await service.ExecuteAsync(orderId, adminId, "cancel")).Success && store.Current.RetourStockRequis && returnedQuantity == 3);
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
var serializer = BsonSerializer.SerializerRegistry.GetSerializer<Commande>();
var filter = DeliveryOrderStore.MatchOriginal(Fresh()).Render(new RenderArgs<Commande>(serializer, BsonSerializer.SerializerRegistry)).ToJson();
Check("Mongo filter checks version, assignment, payment and amount", filter.Contains("versionSuivi") && filter.Contains("livreurId") && filter.Contains("statutPaiement") && filter.Contains("total") && filter.Contains("$exists"));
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
