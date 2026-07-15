namespace IdentityService
{
    /// <summary>
    /// Collection of magic constants
    /// </summary>
    public static class Constants
    {
        // Timeout for database operations
        public static readonly int dbTimeout = 30;

        // Max retry count for database operations
        public static readonly int dbRetryCount = 10;

        public static readonly string GlobalAdmin = "GlobalAdmin";

        // Superseded by GlobalAdmin — SeedData no longer creates these roles, but
        // RoleManagementService.GetRolesAssignableByAsync still references SuperAdmin.
        public static readonly string OneTripAdmin = "OneTripAdmin";
        public static readonly string SuperAdmin = "SuperAdmin";
        public static readonly string Admin = "Admin";
        public static readonly string Manager = "Manager";
        public static readonly string SalesRep = "SalesRep";

    }
}
