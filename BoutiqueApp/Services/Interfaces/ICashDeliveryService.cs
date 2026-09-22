using BoutiqueApp.Models;

namespace BoutiqueApp.Services.Interfaces;

public record DeliveryResult(bool Success, string Message);

public interface ICashDeliveryService
{
    Task<DeliveryResult> ExecuteAsync(string id, string actorId, string action, string? note = null);
}

public interface IDeliveryOrderStore
{
    Task<Commande?> GetAsync(string id);
    Task<bool> SaveAsync(Commande original, Commande updated);
}
