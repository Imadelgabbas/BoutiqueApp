using BoutiqueApp.Models;

namespace BoutiqueApp.Services.Interfaces
{
    public interface ISupportTicketService
    {
        Task<List<SupportTicket>> GetAllAsync();
        Task<SupportTicket?> GetByIdAsync(string id);
        Task<List<SupportTicket>> GetByUserIdAsync(string userId);
        Task<List<SupportTicket>> GetByStatutAsync(string statut);
        Task<SupportTicket> CreateAsync(SupportTicket ticket);
        Task UpdateAsync(string id, SupportTicket ticket);
        Task UpdateStatutAsync(string id, string statut);
        Task AddReponseAsync(string id, string reponse);
        Task DeleteAsync(string id);
    }
}
