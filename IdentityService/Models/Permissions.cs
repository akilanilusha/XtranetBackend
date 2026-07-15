namespace IdentityService.Models
{
    public static class Permissions
    {
        public static class Dashboard
        {
            public const string View = "permissions.dashboard.view";
        }

        public static class Reports
        {
            public const string View = "permissions.reports.view";
            public const string DownloadCsv = "permissions.reports.download_csv";
        }

        public static class Users
        {
            // Tenant-scoped permissions (SuperAdmin, Admin)
            public const string View = "permissions.users.view";
            public const string Create = "permissions.users.create";
            public const string Edit = "permissions.users.edit";
            public const string Deactivate = "permissions.users.deactivate";

            // Cross-tenant permissions (OneTripAdmin only)
            public const string ViewAny = "permissions.users.view.any";
            public const string CreateAny = "permissions.users.create.any";
            public const string EditAny = "permissions.users.edit.any";
            public const string DeactivateAny = "permissions.users.deactivate.any";
        }

        public static class Roles
        {
            // Cross-tenant permissions (OneTripAdmin only)
            public const string ViewAny = "permissions.roles.view.any";
            public const string CreateAny = "permissions.roles.create.any";
            public const string EditAny = "permissions.roles.edit.any";
            public const string DeactivateAny = "permissions.roles.deactivate.any";
        }

        public static class Tenants
        {
            public const string ViewConfig = "permissions.tenants.view_config";
            public const string Create = "permissions.tenants.create";
            public const string Edit = "permissions.tenants.edit";
        }

        public static class Settings
        {
            public const string View = "permissions.settings.view";
            public const string Edit = "permissions.settings.edit";
        }

        public static class HealthCheck
        {
            public const string View = "permissions.healthcheck.view";
        }
        public static class Accounts
        {
            // Empty placeholder — Switch was dead code (no backing endpoint),
            // removed during the Commerce decoupling. Add account-scoped
            // permissions here as they're actually needed.
        }
        public static class Permission
        {
            public const string View = "permissions.permission.view";
        }
    }
}
