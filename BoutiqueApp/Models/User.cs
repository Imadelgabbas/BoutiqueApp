using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using System.ComponentModel.DataAnnotations;
using BoutiqueApp.Utilities;

namespace BoutiqueApp.Models
{
    public class User
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        [BsonElement("nom")]
        public string Nom { get; set; } = null!;

        [BsonElement("prenom")]
        public string Prenom { get; set; } = null!;

        [BsonElement("email")]
        public string Email { get; set; } = null!;

        [BsonElement("telephone")]
        [RegularExpression(@"^(0[5-7])[0-9]{8}$", ErrorMessage = "Format invalide (ex: 0612345678)")]
        public string? Telephone { get; set; }

        [BsonElement("adresse")]
        public string? Adresse { get; set; }

        [BsonElement("ville")]
        public string? Ville { get; set; }

        [BsonElement("codePostal")]
        public string? CodePostal { get; set; }

        [BsonElement("pays")]
        public string? Pays { get; set; }

        [BsonElement("motDePasse")]
        [Required(ErrorMessage = "Veuillez saisir un mot de passe.")]
        [RegularExpression(SecurityRules.StrongPasswordPattern, ErrorMessage = SecurityRules.StrongPasswordErrorMessage)]
        public string MotDePasse { get; set; } = null!;

        [BsonIgnore]
        public string? ConfirmMotDePasse { get; set; }

        [BsonElement("role")]
        public string Role { get; set; } = RolePermissions.UserRole;

        [BsonElement("dateCreation")]
        public DateTime DateCreation { get; set; } = DateTime.Now;

        [BsonElement("actif")]
        public bool Actif { get; set; } = true;

        [BsonElement("isEmailConfirmed")]
        public bool IsEmailVerified { get; set; } = false;

        [BsonIgnore]
        public bool IsEmailConfirmed
        {
            get => IsEmailVerified;
            set => IsEmailVerified = value;
        }

        [BsonElement("emailConfirmToken")]
        public string? EmailConfirmToken { get; set; }

        [BsonElement("emailConfirmTokenExpiry")]
        public DateTime? EmailConfirmTokenExpiry { get; set; }

        [BsonElement("emailVerificationCodeHash")]
        public string? EmailVerificationCode { get; set; }

        [BsonIgnore]
        public string? EmailVerificationCodeHash
        {
            get => EmailVerificationCode;
            set => EmailVerificationCode = value;
        }

        [BsonElement("emailVerificationCodeExpiry")]
        public DateTime? EmailVerificationCodeExpiresAt { get; set; }

        [BsonIgnore]
        public DateTime? EmailVerificationCodeExpiry
        {
            get => EmailVerificationCodeExpiresAt;
            set => EmailVerificationCodeExpiresAt = value;
        }

        [BsonElement("emailVerificationCodeCreatedAt")]
        public DateTime? EmailVerificationCodeCreatedAt { get; set; }

        [BsonElement("passwordResetCode")]
        public string? PasswordResetCode { get; set; }

        [BsonElement("passwordResetCodeCreatedAt")]
        public DateTime? PasswordResetCodeCreatedAt { get; set; }

        [BsonElement("passwordResetCodeExpiresAt")]
        public DateTime? PasswordResetCodeExpiresAt { get; set; }

        [BsonElement("failedLoginAttempts")]
        public int FailedLoginAttempts { get; set; }

        [BsonElement("lockoutEndUtc")]
        public DateTime? LockoutEndUtc { get; set; }

        [BsonElement("pendingEmail")]
        public string? PendingEmail { get; set; }

        [BsonElement("pendingEmailVerificationCode")]
        public string? PendingEmailVerificationCode { get; set; }

        [BsonElement("pendingEmailVerificationCodeCreatedAt")]
        public DateTime? PendingEmailVerificationCodeCreatedAt { get; set; }

        [BsonElement("pendingEmailVerificationCodeExpiresAt")]
        public DateTime? PendingEmailVerificationCodeExpiresAt { get; set; }
    }
}
