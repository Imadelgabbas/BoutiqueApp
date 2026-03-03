using MongoDB.Driver;
using BoutiqueApp.Data;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;

namespace BoutiqueApp.Services
{
    public class SupportTicketService : ISupportTicketService
    {
        private readonly MongoDbContext _context;

        public SupportTicketService(MongoDbContext context)
        {
            _context = context;
        }

        public async Task<List<SupportTicket>> GetAllAsync()
        {
            return await _context.SupportTickets.Find(_ => true).SortByDescending(t => t.DateCreation).ToListAsync();
        }

        public async Task<SupportTicket?> GetByIdAsync(string id)
        {
            return await _context.SupportTickets.Find(t => t.Id == id).FirstOrDefaultAsync();
        }

        public async Task<List<SupportTicket>> GetByUserIdAsync(string userId)
        {
            return await _context.SupportTickets.Find(t => t.UserId == userId).SortByDescending(t => t.DateCreation).ToListAsync();
        }

        public async Task<List<SupportTicket>> GetByStatutAsync(string statut)
        {
            return await _context.SupportTickets.Find(t => t.Statut == statut).SortByDescending(t => t.DateCreation).ToListAsync();
        }

        public async Task<SupportTicket> CreateAsync(SupportTicket ticket)
        {
            await _context.SupportTickets.InsertOneAsync(ticket);
            return ticket;
        }

        public async Task UpdateAsync(string id, SupportTicket ticket)
        {
            ticket.Id = id;
            await _context.SupportTickets.ReplaceOneAsync(t => t.Id == id, ticket);
        }

        public async Task UpdateStatutAsync(string id, string statut)
        {
            var update = Builders<SupportTicket>.Update.Set(t => t.Statut, statut);
            if (statut == "Ferme")
            {
                update = update.Set(t => t.DateFermeture, DateTime.Now);
            }
            await _context.SupportTickets.UpdateOneAsync(t => t.Id == id, update);
        }

        public async Task AddReponseAsync(string id, string reponse)
        {
            var update = Builders<SupportTicket>.Update
                .Set(t => t.Reponse, reponse)
                .Set(t => t.DateReponse, DateTime.Now)
                .Set(t => t.Statut, "Resolu");
            await _context.SupportTickets.UpdateOneAsync(t => t.Id == id, update);
        }

        public async Task DeleteAsync(string id)
        {
            await _context.SupportTickets.DeleteOneAsync(t => t.Id == id);
        }
    }
}
