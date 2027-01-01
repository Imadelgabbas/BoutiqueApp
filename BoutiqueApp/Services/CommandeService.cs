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

        public async Task<List<Commande>> GetByLivreurIdAsync(string livreurId)
        {
            return await _context.Commandes
                .Find(c => c.LivreurId == livreurId)
                .SortByDescending(c => c.DateAssignationLivreur)
                .ThenByDescending(c => c.DateCommande)
                .ToListAsync();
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

        public Task UpdateNotesAsync(string id, string? notes) => _context.Commandes.UpdateOneAsync(
            c => c.Id == id, Builders<Commande>.Update.Set(c => c.Notes, notes));

        public async Task<bool> TryUpdateDeliveryPriceAsync(string id, decimal price)
        {
            if (price < 0) return false;
            var c = await GetByIdAsync(id);
            if (c == null || BoutiqueApp.Utilities.DeliveryWorkflow.HasRecordedPayment(c)) return false;
            if (c.Statut != "EnAttente" && !BoutiqueApp.Utilities.DeliveryWorkflow.IsReady(c.Statut)) return false;
            var result = await _context.Commandes.UpdateOneAsync(DeliveryOrderStore.MatchOriginal(c),
                Builders<Commande>.Update.Set(x => x.FraisLivraison, price).Set(x => x.Total, c.SousTotal + price)
                    .Inc(x => x.VersionSuivi, 1));
            return result.MatchedCount == 1;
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

        public async Task<bool> AssignLivreurAsync(Commande commande, string livreurId, string livreurNom)
        {
            var filter = DeliveryOrderStore.MatchOriginal(commande)
                & Builders<Commande>.Filter.Ne(c => c.LivreurId, livreurId)
                & Builders<Commande>.Filter.In(c => c.Statut, new[]
                {
                    "Approuvee", "Confirmee", "Confirmée", "EnPreparation"
                });
            var update = Builders<Commande>.Update
                .Set(c => c.LivreurId, livreurId)
                .Set(c => c.LivreurNom, livreurNom)
                .Set(c => c.DateAssignationLivreur, DateTime.UtcNow)
                .Inc(c => c.VersionSuivi, 1);

            var result = await _context.Commandes.UpdateOneAsync(filter, update);
            return result.ModifiedCount == 1;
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
