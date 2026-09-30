namespace BoutiqueApp.Models
{
    public sealed class PanierViewModel
    {
        public Panier Panier { get; init; } = new();

        public CartPricing Pricing { get; init; } = new();
    }
}
