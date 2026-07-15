namespace IdentityService.Models
{
    /// <summary>
    /// Defines custom claims used by the Xtranet Identity system
    /// </summary>
    public static class AppClaims
    {
        /// <summary>
        /// JSON array of tenant IDs the user has access to (e.g., ["tenant-id-1", "tenant-id-2"])
        /// </summary>
        public const string ValidTenants = "valid_tenant_ids";

        /// <summary>
        /// Comma-separated tenant names for display purposes
        /// </summary>
        public const string ValidTenantNames = "valid_tenant_names";

        /// <summary>
        /// User's assigned role (e.g., "Admin", "Manager")
        /// </summary>
        public const string CommerceRole = "commerce_role";

        /// <summary>
        /// Permission claim type used for role-based permissions
        /// </summary>
        public const string Permission = "permission";

        /// <summary>
        /// Coarse platform-level category (Platform_Admin, Accomm_Owner, Activity_Owner, Business_Staff)
        /// </summary>
        public const string SystemRole = "system_role";
    }
}
