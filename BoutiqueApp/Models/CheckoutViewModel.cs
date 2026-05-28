using System.ComponentModel.DataAnnotations;

namespace BoutiqueApp.Models
{
    public class CheckoutViewModel
    {
        public Panier Panier { get; set; } = new Panier();

        [Required(ErrorMessage = "L'adresse complete est obligatoire.")]
        [Display(Name = "Adresse complete")]
        public string AdresseLivraison { get; set; } = string.Empty;

        [Required(ErrorMessage = "La ville est obligatoire.")]
        [Display(Name = "Ville")]
        public string VilleLivraison { get; set; } = string.Empty;

        [Display(Name = "Code postal")]
        public string? CodePostalLivraison { get; set; }

        [Required(ErrorMessage = "Le numero de telephone est obligatoire.")]
        [Phone(ErrorMessage = "Veuillez saisir un numero de telephone valide.")]
        [Display(Name = "Numero de telephone")]
        public string Telephone { get; set; } = string.Empty;

        [Display(Name = "Notes / Instructions de livraison")]
        public string? Notes { get; set; }

        public decimal FraisLivraison { get; set; }

        public decimal MontantMinLivraisonGratuite { get; set; }

        public decimal SousTotal => Panier?.Total ?? 0m;

        public decimal Total => SousTotal + FraisLivraison;

        public decimal MontantRestantLivraison => Math.Max(0m, MontantMinLivraisonGratuite - SousTotal);

        public int NombreArticles => Panier?.Items?.Sum(item => Math.Max(0, item.Quantite)) ?? 0;
    }
}
