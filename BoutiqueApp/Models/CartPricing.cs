namespace BoutiqueApp.Models
{
    public sealed class CartPricing
    {
        public decimal SousTotal { get; init; }

        public decimal FraisLivraison { get; init; }

        public decimal Total { get; init; }

        public decimal MontantMinLivraisonGratuite { get; init; }

        public decimal MontantRestantLivraison { get; init; }

        public void ApplyTo(Commande commande)
        {
            ArgumentNullException.ThrowIfNull(commande);

            commande.SousTotal = SousTotal;
            commande.FraisLivraison = FraisLivraison;
            commande.Total = Total;
        }
    }
}
