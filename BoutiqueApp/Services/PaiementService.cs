using MongoDB.Driver;
using BoutiqueApp.Data;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;

namespace BoutiqueApp.Services
{
    public class PaiementService : IPaiementService
    {
        private readonly MongoDbContext _context;

        public PaiementService(MongoDbContext context)
        {
            _context = context;
        }

        public async Task<List<Paiement>> GetAllAsync()
        {
            return await _context.Paiements.Find(_ => true).SortByDescending(p => p.DatePaiement).ToListAsync();
        }

        public async Task<Paiement?> GetByIdAsync(string id)
        {
            return await _context.Paiements.Find(p => p.Id == id).FirstOrDefaultAsync();
        }

        public async Task<Paiement?> GetByCommandeIdAsync(string commandeId)
        {
            return await _context.Paiements.Find(p => p.CommandeId == commandeId).FirstOrDefaultAsync();
        }

        public async Task<List<Paiement>> GetByUserIdAsync(string userId)
        {
            return await _context.Paiements.Find(p => p.UserId == userId).SortByDescending(p => p.DatePaiement).ToListAsync();
        }

        public async Task<List<Paiement>> GetByStatutAsync(string statut)
        {
            return await _context.Paiements.Find(p => p.Statut == statut).ToListAsync();
        }

        public async Task<Paiement> CreateAsync(Paiement paiement)
        {
            paiement.Reference = $"PAY-{DateTime.Now:yyyyMMddHHmmss}-{Guid.NewGuid().ToString().Substring(0, 8).ToUpper()}";
            await _context.Paiements.InsertOneAsync(paiement);
            return paiement;
        }

        public async Task UpdateAsync(string id, Paiement paiement)
        {
            paiement.Id = id;
            await _context.Paiements.ReplaceOneAsync(p => p.Id == id, paiement);
        }

        public async Task UpdateStatutAsync(string id, string statut)
        {
            var update = Builders<Paiement>.Update.Set(p => p.Statut, statut);
            if (statut == "Complete")
            {
                update = update.Set(p => p.DateConfirmation, DateTime.Now);
            }
            await _context.Paiements.UpdateOneAsync(p => p.Id == id, update);
        }

        public async Task DeleteAsync(string id)
        {
            await _context.Paiements.DeleteOneAsync(p => p.Id == id);
        }
    }
}
