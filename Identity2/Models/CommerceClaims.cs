namespace Identity2.Models
{
    /// <summary>
    /// Defines custom claims used by the Commerce Identity system
    /// </summary>
    public static class CommerceClaims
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
    }
}
