namespace Identity2.Models
{
    public static class Permissions
    {
        public static class Dashboard
        {
            public const string View = "permissions.dashboard.view";
        }

        public static class OrderManagement
        {
            public const string View = "permissions.order_manage.view";
            public const string Edit = "permissions.order_manage.edit";
            public const string DownloadCsv = "permissions.order_manage.download_csv";
        }

        public static class NewOrders
        {
            public const string View = "permissions.new_orders.view";
            public const string Create = "permissions.new_orders.create";
        }

        public static class Products
        {
            public const string View = "permissions.products.view";
            public const string Edit = "permissions.products.edit";
            public const string Import = "permissions.products.import";
            public const string DownloadCsv = "permissions.products.download_csv";
            public const string Create = "permissions.products.create";
        }

        public static class Attributes
        {
            public const string View = "permissions.attributes.view";
            public const string Create = "permissions.attributes.create";
            public const string Edit = "permissions.attributes.edit";
            public const string Delete = "permissions.attributes.delete";
        }

        public static class ProductCategories
        {
            public const string View = "permissions.product_categories.view";
            public const string Edit = "permissions.product_categories.edit";
            public const string DownloadCsv = "permissions.product_categories.download_csv";
        }

        public static class Suppliers
        {
            public const string View = "permissions.suppliers.view";
            public const string Create = "permissions.suppliers.create";
            public const string Edit = "permissions.suppliers.edit";
            public const string DownloadCsv = "permissions.suppliers.download_csv";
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

        public static class Discounts
        {
            public const string View = "permissions.discounts.view";
            public const string Create = "permissions.discounts.create";
            public const string Edit = "permissions.discounts.edit";
        }

        public static class CancellationRequests
        {
            public const string View = "permissions.cancellationrequests.view";
            public const string Create = "permissions.cancellationrequests.create";
            public const string Edit = "permissions.cancellationrequests.edit";
            public const string Delete = "permissions.cancellationrequests.delete";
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

        public static class Adapters
        {
            public const string View = "permissions.adapters.view";
            public const string Edit = "permissions.adapters.edit";
            public const string Configure = "permissions.adapters.configure";
            public const string Sync = "permissions.adapters.sync";
            public const string ActiveStatus = "permissions.adapters.active_status";
        }

        public static class Commerce
        {
            public const string AvailabilitySearch = "permissions.availability.search";
        }
        public static class HealthCheck
        {
            public const string View = "permissions.healthcheck.view";
        }
        public static class Accounts
        {
            public const string Switch = "permissions.accounts.switch";
        }
        public static class Permission
        {
            public const string View = "permissions.permission.view";
        }
    }
}
