namespace BoutiqueApp.Utilities;

public static class NotificationRoutes
{
    public static string OrderDetails(string? role, string commandeId, string? returnUrl = null)
    {
        var detailsUrl = RolePermissions.IsLivreur(role)
            ? $"/Livreur/Details/{commandeId}"
            : $"/Commandes/Details/{commandeId}";

        return IsSafeLocalReturnUrl(returnUrl)
            ? $"{detailsUrl}?returnUrl={Uri.EscapeDataString(returnUrl!)}"
            : detailsUrl;
    }

    private static bool IsSafeLocalReturnUrl(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl))
        {
            return false;
        }

        return (returnUrl[0] == '/' && (returnUrl.Length == 1 || (returnUrl[1] != '/' && returnUrl[1] != '\\')))
            || (returnUrl.Length > 1 && returnUrl[0] == '~' && returnUrl[1] == '/');
    }
}