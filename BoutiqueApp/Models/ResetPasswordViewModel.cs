using System.ComponentModel.DataAnnotations;
using BoutiqueApp.Utilities;

namespace BoutiqueApp.Models
{
    public class ResetPasswordViewModel
    {
        [Required(ErrorMessage = "Veuillez saisir votre adresse email.")]
        [EmailAddress(ErrorMessage = "Veuillez saisir une adresse email valide.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Veuillez saisir le code de reinitialisation.")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "Le code doit contenir 6 chiffres.")]
        public string Code { get; set; } = string.Empty;

        [Required(ErrorMessage = "Veuillez saisir un nouveau mot de passe.")]
        [MinLength(8, ErrorMessage = "Le mot de passe doit contenir au moins 8 caracteres.")]
        [RegularExpression(SecurityRules.StrongPasswordPattern, ErrorMessage = SecurityRules.StrongPasswordErrorMessage)]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Veuillez confirmer le nouveau mot de passe.")]
        [Compare("NewPassword", ErrorMessage = "La confirmation du mot de passe ne correspond pas.")]
        [DataType(DataType.Password)]
        public string ConfirmPassword { get; set; } = string.Empty;

        public string MaskedEmail { get; set; } = string.Empty;

        public DateTime? ExpiresAt { get; set; }
    }
}
