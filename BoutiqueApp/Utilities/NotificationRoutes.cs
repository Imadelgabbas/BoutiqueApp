namespace BoutiqueApp.Utilities;

public static class NotificationRoutes
{
    public static string OrderDetails(string? role, string commandeId)
        => RolePermissions.IsLivreur(role)
            ? $"/Livreur/Details/{commandeId}"
            : $"/Commandes/Details/{commandeId}";
}