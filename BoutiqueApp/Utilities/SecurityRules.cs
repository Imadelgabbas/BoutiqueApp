using System.Text.RegularExpressions;

namespace BoutiqueApp.Utilities
{
    public static class SecurityRules
    {
        public const string StrongPasswordPattern = @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{8,}$";
        public const string StrongPasswordErrorMessage = "Le mot de passe doit contenir au moins 8 caracteres, une majuscule, une minuscule et un chiffre.";
        public const int LockoutMaxAttempts = 5;
        public const int LockoutDurationMinutes = 10;
        public const int CodeCooldownSeconds = 60;

        public static bool IsStrongPassword(string? password)
        {
            return !string.IsNullOrWhiteSpace(password) && Regex.IsMatch(password, StrongPasswordPattern);
        }

        public static int GetCooldownRemainingSeconds(DateTime? createdAtUtc, DateTime nowUtc)
        {
            if (!createdAtUtc.HasValue)
            {
                return 0;
            }

            var elapsedSeconds = (int)Math.Floor((nowUtc - createdAtUtc.Value).TotalSeconds);
            var remainingSeconds = CodeCooldownSeconds - elapsedSeconds;
            return remainingSeconds > 0 ? remainingSeconds : 0;
        }
    }
}
