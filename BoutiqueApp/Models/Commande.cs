using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace BoutiqueApp.Models
{
    public class Commande
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        [BsonElement("numeroCommande")]
        public string NumeroCommande { get; set; } = null!;

        [BsonElement("userId")]
        public string UserId { get; set; } = null!;

        [BsonElement("nomClient")]
        public string? NomClient { get; set; }

        [BsonElement("emailClient")]
        public string? EmailClient { get; set; }

        [BsonElement("telephoneClient")]
        public string? TelephoneClient { get; set; }

        [BsonElement("adresseLivraison")]
        public string AdresseLivraison { get; set; } = null!;

        [BsonElement("villeLivraison")]
        public string? VilleLivraison { get; set; }

        [BsonElement("codePostalLivraison")]
        public string? CodePostalLivraison { get; set; }

        [BsonElement("items")]
        public List<CommandeItem> Items { get; set; } = new List<CommandeItem>();

        [BsonElement("sousTotal")]
        public decimal SousTotal { get; set; }

        [BsonElement("fraisLivraison")]
        public decimal FraisLivraison { get; set; } = 0;

        [BsonElement("total")]
        public decimal Total { get; set; }

        [BsonElement("statut")]
        public string Statut { get; set; } = "EnAttente"; // EnAttente, Approuvee, Refusee, EnPreparation, Expediee, Livree, Annulee

        [BsonElement("statutPaiement")]
        public string StatutPaiement { get; set; } = "NonPaye"; // NonPaye, EnAttente, Paye, Rembourse

        [BsonElement("methodePaiement")]
        public string? MethodePaiement { get; set; } // EnLigne, SurPlace

        [BsonElement("dateCommande")]
        public DateTime DateCommande { get; set; } = DateTime.Now;

        [BsonElement("dateApprobation")]
        public DateTime? DateApprobation { get; set; }

        [BsonElement("livreurId")]
        [BsonIgnoreIfNull]
        public string? LivreurId { get; set; }

        [BsonElement("livreurNom")]
        [BsonIgnoreIfNull]
        public string? LivreurNom { get; set; }

        [BsonElement("dateAssignationLivreur")]
        [BsonIgnoreIfNull]
        public DateTime? DateAssignationLivreur { get; set; }

        [BsonElement("dateDebutLivraison")]
        [BsonIgnoreIfNull]
        public DateTime? DateDebutLivraison { get; set; }

        [BsonElement("dateLivraison")]
        public DateTime? DateLivraison { get; set; }

        [BsonElement("noteLivraison")]
        [BsonIgnoreIfNull]
        public string? NoteLivraison { get; set; }

        [BsonElement("paiementEncaisse")]
        [BsonIgnoreIfNull]
        public bool? PaiementEncaisse { get; set; }

        [BsonElement("versionSuivi")]
        public long VersionSuivi { get; set; }
        [BsonElement("montantEncaisse")]
        public decimal MontantEncaisse { get; set; }
        [BsonElement("dateEncaissement")]
        public DateTime? DateEncaissement { get; set; }
        [BsonElement("encaisseParId")]
        public string? EncaisseParId { get; set; }
        [BsonElement("encaisseParNom")]
        public string? EncaisseParNom { get; set; }
        [BsonElement("dateRemiseFonds")]
        public DateTime? DateRemiseFonds { get; set; }
        [BsonElement("remiseConfirmeeParId")]
        public string? RemiseConfirmeeParId { get; set; }
        [BsonElement("retourStockRequis")]
        public bool RetourStockRequis { get; set; }
        [BsonElement("retourStockEnCours")]
        public bool RetourStockEnCours { get; set; }
        [BsonElement("retourStockConfirme")]
        public bool RetourStockConfirme { get; set; }
        [BsonElement("historiqueLivraison")]
        public List<DeliveryEvent> HistoriqueLivraison { get; set; } = new();

        [BsonElement("notes")]
        public string? Notes { get; set; }
    }

    public class CommandeItem
    {
        [BsonElement("produitId")]
        public string ProduitId { get; set; } = null!;

        [BsonElement("nomProduit")]
        public string NomProduit { get; set; } = null!;

        [BsonElement("prix")]
        public decimal Prix { get; set; }

        [BsonElement("quantite")]
        public int Quantite { get; set; }

        [BsonElement("taille")]
        public string? Taille { get; set; }

        [BsonElement("couleur")]
        public string? Couleur { get; set; }

        [BsonIgnore]
        public decimal SousTotal => Prix * Quantite;
    }
}
