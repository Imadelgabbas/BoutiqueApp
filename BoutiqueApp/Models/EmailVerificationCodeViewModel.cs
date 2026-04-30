using System.ComponentModel.DataAnnotations;

namespace BoutiqueApp.Models
{
    public class EmailVerificationCodeViewModel
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Veuillez saisir le code de verification.")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "Le code doit contenir 6 chiffres.")]
        public string Code { get; set; } = string.Empty;

        public string MaskedEmail { get; set; } = string.Empty;

        public DateTime? ExpiresAt { get; set; }
    }
}
