using System.ComponentModel.DataAnnotations;

namespace BoutiqueApp.Models
{
    public class VerifyNewEmailViewModel
    {
        public string CurrentEmail { get; set; } = string.Empty;

        public string PendingEmail { get; set; } = string.Empty;

        public string MaskedPendingEmail { get; set; } = string.Empty;

        [Required(ErrorMessage = "Veuillez saisir le code de verification.")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "Le code doit contenir 6 chiffres.")]
        public string Code { get; set; } = string.Empty;

        public DateTime? ExpiresAt { get; set; }
    }
}
