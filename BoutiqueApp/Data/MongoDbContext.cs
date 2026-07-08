using Microsoft.Extensions.Options;
using MongoDB.Driver;
using BoutiqueApp.Models;

namespace BoutiqueApp.Data
{
    public class MongoDbContext
    {
        private readonly IMongoDatabase _database;

        public MongoDbContext(IOptions<MongoDbSettings> settings)
        {
            var client = new MongoClient(settings.Value.ConnectionString);
            _database = client.GetDatabase(settings.Value.DatabaseName);
        }

        public IMongoCollection<User> Users => _database.GetCollection<User>("Users");
        public IMongoCollection<Produit> Produits => _database.GetCollection<Produit>("Produits");
        public IMongoCollection<Categorie> Categories => _database.GetCollection<Categorie>("Categories");
        public IMongoCollection<Commande> Commandes => _database.GetCollection<Commande>("Commandes");
        public IMongoCollection<Paiement> Paiements => _database.GetCollection<Paiement>("Paiements");
        public IMongoCollection<Panier> Paniers => _database.GetCollection<Panier>("Paniers");
        public IMongoCollection<Wishlist> Wishlists => _database.GetCollection<Wishlist>("Wishlists");
        public IMongoCollection<Log> Logs => _database.GetCollection<Log>("Logs");
        public IMongoCollection<SupportTicket> SupportTickets => _database.GetCollection<SupportTicket>("SupportTickets");
        public IMongoCollection<Settings> Settings => _database.GetCollection<Settings>("Settings");
        public IMongoCollection<ContactMessage> ContactMessages => _database.GetCollection<ContactMessage>("ContactMessages");
        public IMongoCollection<HeroSettings> HeroSettings => _database.GetCollection<HeroSettings>("HeroSettings");
        public IMongoCollection<Notification> Notifications => _database.GetCollection<Notification>("Notifications");
    }
}
