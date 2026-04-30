using System.ComponentModel.DataAnnotations;

namespace BoutiqueApp.Models
{
    public class ForgotPasswordViewModel
    {
        [Required(ErrorMessage = "Veuillez saisir votre adresse email.")]
        [EmailAddress(ErrorMessage = "Veuillez saisir une adresse email valide.")]
        public string Email { get; set; } = string.Empty;
    }
}
