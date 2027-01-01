using BoutiqueApp.Models;

namespace BoutiqueApp.Services
{
    public static class CartPricingCalculator
    {
        public static CartPricing Calculate(Panier panier, Settings settings)
        {
            ArgumentNullException.ThrowIfNull(panier);
            ArgumentNullException.ThrowIfNull(settings);

            var sousTotal = panier.Items.Sum(item => item.SousTotal);
            var fraisLivraison = sousTotal >= settings.MontantMinLivraisonGratuite
                ? 0m
                : settings.FraisLivraisonDefault;

            return new CartPricing
            {
                SousTotal = sousTotal,
                FraisLivraison = fraisLivraison,
                Total = sousTotal + fraisLivraison,
                MontantMinLivraisonGratuite = settings.MontantMinLivraisonGratuite,
                MontantRestantLivraison = Math.Max(0m, settings.MontantMinLivraisonGratuite - sousTotal)
            };
        }
    }
}
