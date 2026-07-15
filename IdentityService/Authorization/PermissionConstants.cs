namespace IdentityService.Authorization
{
    /// <summary>
    /// Contains all permission strings used in the IdentityService service.
    /// </summary>
    public static class PermissionConstants
    {
        // Dashboard
        public const string DashboardView = "permissions.dashboard.view";

        // Reports
        public const string ReportsDownloadCsv = "permissions.reports.download_csv";
        public const string ReportsView = "permissions.reports.view";

        // Roles
        public const string RolesCreateAny = "permissions.roles.create.any";
        public const string RolesDeactivateAny = "permissions.roles.deactivate.any";
        public const string RolesEditAny = "permissions.roles.edit.any";
        public const string RolesViewAny = "permissions.roles.view.any";

        // Settings
        public const string SettingsEdit = "permissions.settings.edit";
        public const string SettingsView = "permissions.settings.view";

        // Tenants
        public const string TenantsCreate = "permissions.tenants.create";
        public const string TenantsEdit = "permissions.tenants.edit";
        public const string TenantsViewConfig = "permissions.tenants.view_config";

        // Users
        public const string UsersCreate = "permissions.users.create";
        public const string UsersDeactivate = "permissions.users.deactivate";
        public const string UsersEdit = "permissions.users.edit";
        public const string UsersView = "permissions.users.view";

        //HealthCheck
        public const string HealthCheck = "permissions.healthcheck.view";

    }
}
