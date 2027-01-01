namespace BoutiqueApp.Utilities
{
    public static class RolePermissions
    {
        public const string UserRole = "User";
        public const string LegacyUserRole = "Client";
        public const string LivreurRole = "Livreur";
        public const string AdminRole = "Admin";
        public const string SuperAdminRole = "SuperAdmin";

        public static bool IsStandardUser(string? role)
        {
            return string.IsNullOrWhiteSpace(role)
                || string.Equals(role, UserRole, StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, LegacyUserRole, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsAdmin(string? role)
        {
            return string.Equals(role, AdminRole, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsLivreur(string? role)
        {
            return string.Equals(role, LivreurRole, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsSuperAdmin(string? role)
        {
            return string.Equals(role, SuperAdminRole, StringComparison.OrdinalIgnoreCase);
        }

        public static bool CanAccessAdmin(string? role)
        {
            return IsAdmin(role) || IsSuperAdmin(role);
        }

        public static bool CanSuperviseOrders(string? role)
        {
            return CanAccessAdmin(role);
        }

        public static bool CanOperateAssignedDelivery(string? role, string? actorId, BoutiqueApp.Models.Commande? commande)
        {
            return IsLivreur(role)
                && !string.IsNullOrWhiteSpace(actorId)
                && commande != null
                && string.Equals(commande.LivreurId, actorId, StringComparison.Ordinal);
        }

        public static bool CanRecordDeliveredPayment(string? role, string? actorId, BoutiqueApp.Models.Commande? commande)
        {
            return CanOperateAssignedDelivery(role, actorId, commande) || CanSuperviseOrders(role);
        }

        public static bool IsExceptionalOrderOperation(string? role, string? actorId, BoutiqueApp.Models.Commande? commande, string? action)
        {
            return string.Equals(action, "collect", StringComparison.OrdinalIgnoreCase)
                && CanSuperviseOrders(role)
                && !CanOperateAssignedDelivery(role, actorId, commande);
        }

        public static string NormalizeRoleForStorage(string? role)
        {
            if (IsSuperAdmin(role))
            {
                return SuperAdminRole;
            }

            if (IsAdmin(role))
            {
                return AdminRole;
            }

            if (IsLivreur(role))
            {
                return LivreurRole;
            }

            return UserRole;
        }

        public static string GetDisplayRole(string? role)
        {
            return NormalizeRoleForStorage(role);
        }

        public static string GetDisplayRoleLabel(string? role)
        {
            return NormalizeRoleForStorage(role) switch
            {
                SuperAdminRole => "SuperAdmin",
                AdminRole => "Admin",
                LivreurRole => "Livreur",
                _ => "User"
            };
        }

        private static bool IsManagedNonAdminRole(string? role)
        {
            return IsStandardUser(role) || IsLivreur(role);
        }

        public static bool CanEditManagedUser(string? actorRole, string? actorId, BoutiqueApp.Models.User? target)
        {
            if (!CanAccessAdmin(actorRole) || target == null || string.IsNullOrWhiteSpace(target.Id))
            {
                return false;
            }

            if (string.Equals(actorId, target.Id, StringComparison.Ordinal))
            {
                return false;
            }

            if (IsAdmin(actorRole))
            {
                return IsManagedNonAdminRole(target.Role);
            }

            return IsSuperAdmin(actorRole);
        }

        public static bool CanToggleUserActive(string? actorRole, string? actorId, BoutiqueApp.Models.User? target, int superAdminCount)
        {
            if (!CanEditManagedUser(actorRole, actorId, target) || target == null)
            {
                return false;
            }

            if (IsAdmin(actorRole))
            {
                return IsManagedNonAdminRole(target.Role);
            }

            if (IsSuperAdmin(target.Role))
            {
                return superAdminCount > 1;
            }

            return IsSuperAdmin(actorRole);
        }

        public static bool CanDeleteManagedUser(string? actorRole, string? actorId, BoutiqueApp.Models.User? target, int superAdminCount)
        {
            return CanToggleUserActive(actorRole, actorId, target, superAdminCount);
        }

        public static bool CanChangeManagedRole(string? actorRole, string? actorId, BoutiqueApp.Models.User? target, string? requestedRole)
        {
            if (!CanAccessAdmin(actorRole) || target == null || string.IsNullOrWhiteSpace(target.Id))
            {
                return false;
            }

            if (string.Equals(actorId, target.Id, StringComparison.Ordinal))
            {
                return false;
            }

            var normalizedTargetRole = NormalizeRoleForStorage(target.Role);
            var normalizedRequestedRole = NormalizeRoleForStorage(requestedRole);

            if (normalizedTargetRole == SuperAdminRole || normalizedRequestedRole == SuperAdminRole)
            {
                return false;
            }

            if (normalizedTargetRole == normalizedRequestedRole)
            {
                return false;
            }

            if (IsAdmin(actorRole))
            {
                return IsManagedNonAdminRole(target.Role)
                    && (normalizedRequestedRole == UserRole || normalizedRequestedRole == LivreurRole);
            }

            return (IsStandardUser(target.Role) && normalizedRequestedRole == AdminRole)
                || (IsAdmin(target.Role) && normalizedRequestedRole == UserRole)
                || (IsManagedNonAdminRole(target.Role)
                    && (normalizedRequestedRole == UserRole || normalizedRequestedRole == LivreurRole));
        }
    }
}
