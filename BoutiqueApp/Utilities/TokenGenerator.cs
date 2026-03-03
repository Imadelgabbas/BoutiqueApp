using System.Security.Cryptography;
using System.Text;

namespace BoutiqueApp.Utilities
{
    public static class TokenGenerator
    {
        public static string GenerateEmailConfirmationToken()
        {
            var tokenBuffer = new byte[32];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(tokenBuffer);
            }
            return Convert.ToBase64String(tokenBuffer);
        }
    }
}
