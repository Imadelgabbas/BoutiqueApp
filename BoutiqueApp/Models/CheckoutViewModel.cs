using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace BoutiqueApp.Models
{
    public class CheckoutViewModel
    {
        private const string RequiredTextPattern = @"^(?=.*\S).+$";
        private const string MoroccanPhonePattern = @"^\s*(0[67][0-9]{8}|\+212[67][0-9]{8})\s*$";

        [ValidateNever]
        public Panier Panier { get; set; } = new Panier();

        [Required(ErrorMessage = "L'adresse complete est obligatoire.")]
        [RegularExpression(RequiredTextPattern, ErrorMessage = "L'adresse complete est obligatoire.")]
        [Display(Name = "Adresse complete")]
        public string AdresseLivraison { get; set; } = string.Empty;

        [Required(ErrorMessage = "La ville est obligatoire.")]
        [RegularExpression(RequiredTextPattern, ErrorMessage = "La ville est obligatoire.")]
        [Display(Name = "Ville")]
        public string VilleLivraison { get; set; } = string.Empty;

        [Display(Name = "Code postal")]
        public string? CodePostalLivraison { get; set; }

        [Required(ErrorMessage = "Le numero de telephone est obligatoire.")]
        [RegularExpression(MoroccanPhonePattern, ErrorMessage = "Veuillez saisir un numero marocain valide: 0612345678, 0712345678, +212612345678 ou +212712345678.")]
        [Display(Name = "Numero de telephone")]
        public string Telephone { get; set; } = string.Empty;

        [Display(Name = "Notes / Instructions de livraison")]
        public string? Notes { get; set; }

        [ValidateNever]
        public CartPricing Pricing { get; set; } = new();

        public decimal FraisLivraison => Pricing.FraisLivraison;

        public decimal MontantMinLivraisonGratuite => Pricing.MontantMinLivraisonGratuite;

        public decimal SousTotal => Pricing.SousTotal;

        public decimal Total => Pricing.Total;

        public decimal MontantRestantLivraison => Pricing.MontantRestantLivraison;

        public int NombreArticles => Panier?.Items?.Sum(item => Math.Max(0, item.Quantite)) ?? 0;
    }
}
