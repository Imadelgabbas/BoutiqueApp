using MongoDB.Driver;
using BoutiqueApp.Data;
using BoutiqueApp.Models;
using BoutiqueApp.Services.Interfaces;

namespace BoutiqueApp.Services
{
    public class CommandeService : ICommandeService
    {
        private readonly MongoDbContext _context;
        private static readonly string[] ConfirmedDeliveryStatuses = { "Approuvee", "Confirmée", "Confirmee" };
        private static readonly string[] DeliveryInProgressStatuses = { "Expediee", "LivraisonEnCours" };
        private const string DeliveryInProgressStatus = "Expediee";
        private const string DeliveredStatus = "Livree";
        private const string FailedDeliveryStatus = "EchecLivraison";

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

        public async Task AssignLivreurAsync(string commandeId, string livreurId, string livreurNom)
        {
            var update = Builders<Commande>.Update
                .Set(c => c.LivreurId, livreurId)
                .Set(c => c.LivreurNom, livreurNom)
                .Set(c => c.DateAssignationLivreur, DateTime.Now);

            await _context.Commandes.UpdateOneAsync(c => c.Id == commandeId, update);
        }

        public async Task<bool> StartLivreurDeliveryAsync(string commandeId, string livreurId)
        {
            var filter = Builders<Commande>.Filter.And(
                Builders<Commande>.Filter.Eq(c => c.Id, commandeId),
                Builders<Commande>.Filter.Eq(c => c.LivreurId, livreurId),
                Builders<Commande>.Filter.In(c => c.Statut, ConfirmedDeliveryStatuses));

            var update = Builders<Commande>.Update
                .Set(c => c.Statut, DeliveryInProgressStatus)
                .Set(c => c.DateDebutLivraison, DateTime.Now);

            var result = await _context.Commandes.UpdateOneAsync(filter, update);
            return result.ModifiedCount > 0;
        }

        public async Task<bool> MarkLivreurDeliveredAsync(string commandeId, string livreurId, bool paiementEncaisse)
        {
            var filter = Builders<Commande>.Filter.And(
                Builders<Commande>.Filter.Eq(c => c.Id, commandeId),
                Builders<Commande>.Filter.Eq(c => c.LivreurId, livreurId),
                Builders<Commande>.Filter.In(c => c.Statut, DeliveryInProgressStatuses));

            var update = Builders<Commande>.Update
                .Set(c => c.Statut, DeliveredStatus)
                .Set(c => c.DateLivraison, DateTime.Now)
                .Set(c => c.PaiementEncaisse, paiementEncaisse);

            var result = await _context.Commandes.UpdateOneAsync(filter, update);
            return result.ModifiedCount > 0;
        }

        public async Task<bool> MarkLivreurFailedAsync(string commandeId, string livreurId, string noteLivraison)
        {
            var filter = Builders<Commande>.Filter.And(
                Builders<Commande>.Filter.Eq(c => c.Id, commandeId),
                Builders<Commande>.Filter.Eq(c => c.LivreurId, livreurId),
                Builders<Commande>.Filter.In(c => c.Statut, DeliveryInProgressStatuses));

            var update = Builders<Commande>.Update
                .Set(c => c.Statut, FailedDeliveryStatus)
                .Set(c => c.NoteLivraison, noteLivraison);

            var result = await _context.Commandes.UpdateOneAsync(filter, update);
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
