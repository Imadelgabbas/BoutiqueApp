namespace BoutiqueApp.Models
{
    public class WishlistPageViewModel
    {
        public List<WishlistProductCardViewModel> Items { get; set; } = new List<WishlistProductCardViewModel>();

        public int Count => Items.Count;
    }

    public class WishlistProductCardViewModel
    {
        public string Id { get; set; } = string.Empty;

        public string ProductId { get; set; } = string.Empty;

        public string Name { get; set; } = "Produit Maison Cuir";

        public string Title { get; set; } = "Produit Maison Cuir";

        public string Brand { get; set; } = string.Empty;

        public string Category { get; set; } = string.Empty;

        public string Image { get; set; } = "/images/default-shoe.jpg";

        public string ImageSrc { get; set; } = "/images/default-shoe.jpg";

        public string ImageAlt { get; set; } = "Produit Maison Cuir";

        public string Price { get; set; } = "Prix indisponible";

        public string OriginalPrice { get; set; } = string.Empty;

        public string Url { get; set; } = "/Produits";

        public string DetailsHref { get; set; } = "/Produits";
    }
}
