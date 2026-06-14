using MongoDB.Driver;
using BoutiqueApp.Data;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;

namespace BoutiqueApp.Services
{
    public class CommandeService : ICommandeService
    {
        private readonly MongoDbContext _context;

        public CommandeService(MongoDbContext context)
        {
            _context = context;
        }

        public async Task<List<Commande>> GetAllAsync()
        {
            return await _context.Commandes.Find(_ => true).SortByDescending(c => c.DateCommande).ToListAsync();
        }

        public async Task<Commande?> GetByIdAsync(string id)
        {
            return await _context.Commandes.Find(c => c.Id == id).FirstOrDefaultAsync();
        }

        public async Task<List<Commande>> GetByUserIdAsync(string userId)
        {
            return await _context.Commandes.Find(c => c.UserId == userId).SortByDescending(c => c.DateCommande).ToListAsync();
        }

        public async Task<List<Commande>> GetByStatutAsync(string statut)
        {
            return await _context.Commandes.Find(c => c.Statut == statut).SortByDescending(c => c.DateCommande).ToListAsync();
        }

        public async Task<Commande> CreateAsync(Commande commande)
        {
            commande.NumeroCommande = await GenerateNumeroCommandeAsync();
            await _context.Commandes.InsertOneAsync(commande);
            return commande;
        }

        public async Task UpdateAsync(string id, Commande commande)
        {
            commande.Id = id;
            await _context.Commandes.ReplaceOneAsync(c => c.Id == id, commande);
        }

        public async Task UpdateStatutAsync(string id, string statut)
        {
            var update = BuildStatutUpdate(statut);
            await _context.Commandes.UpdateOneAsync(c => c.Id == id, update);
        }

        public async Task<bool> TryUpdateStatutAsync(string id, string expectedStatut, string statut)
        {
            var update = BuildStatutUpdate(statut);
            var result = await _context.Commandes.UpdateOneAsync(
                c => c.Id == id && c.Statut == expectedStatut,
                update);

            return result.ModifiedCount > 0;
        }

        public async Task UpdateStatutPaiementAsync(string id, string statutPaiement)
        {
            var update = Builders<Commande>.Update.Set(c => c.StatutPaiement, statutPaiement);
            await _context.Commandes.UpdateOneAsync(c => c.Id == id, update);
        }

        public async Task DeleteAsync(string id)
        {
            await _context.Commandes.DeleteOneAsync(c => c.Id == id);
        }

        public async Task<string> GenerateNumeroCommandeAsync()
        {
            var count = await _context.Commandes.CountDocumentsAsync(_ => true);
            return $"CMD-{DateTime.Now:yyyyMMdd}-{(count + 1):D4}";
        }

        private static UpdateDefinition<Commande> BuildStatutUpdate(string statut)
        {
            var update = Builders<Commande>.Update.Set(c => c.Statut, statut);
            if (statut == "Approuvee")
            {
                update = update.Set(c => c.DateApprobation, DateTime.Now);
            }

            return update;
        }
    }
}
