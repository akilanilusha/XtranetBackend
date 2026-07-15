namespace Identity2.Authorization
{
    /// <summary>
    /// Contains all permission strings used in the Identity2 service.
    /// </summary>
    public static class PermissionConstants
    {
        // Accounts
        public const string AccountsSwitch = "permissions.accounts.switch";

        // Adapters
        public const string AdaptersActiveStatus = "permissions.adapters.active_status";
        public const string AdaptersConfigure = "permissions.adapters.configure";
        public const string AdaptersEdit = "permissions.adapters.edit";
        public const string AdaptersSync = "permissions.adapters.sync";
        public const string AdaptersView = "permissions.adapters.view";

        // Attributes
        public const string AttributesCreate = "permissions.attributes.create";
        public const string AttributesDelete = "permissions.attributes.delete";
        public const string AttributesEdit = "permissions.attributes.edit";
        public const string AttributesView = "permissions.attributes.view";

        // Availability
        public const string AvailabilitySearch = "permissions.availability.search";

        // Cancellation Requests
        public const string CancellationRequestsCreate = "permissions.cancellationrequests.create";
        public const string CancellationRequestsDelete = "permissions.cancellationrequests.delete";
        public const string CancellationRequestsEdit = "permissions.cancellationrequests.edit";
        public const string CancellationRequestsView = "permissions.cancellationrequests.view";

        // Dashboard
        public const string DashboardView = "permissions.dashboard.view";

        // New Orders
        public const string NewOrdersCreate = "permissions.new_orders.create";
        public const string NewOrdersView = "permissions.new_orders.view";

        // Order Management
        public const string OrderManageDownloadCsv = "permissions.order_manage.download_csv";
        public const string OrderManageEdit = "permissions.order_manage.edit";
        public const string OrderManageView = "permissions.order_manage.view";

        // Product Categories
        public const string ProductCategoriesDownloadCsv = "permissions.product_categories.download_csv";
        public const string ProductCategoriesEdit = "permissions.product_categories.edit";
        public const string ProductCategoriesView = "permissions.product_categories.view";

        // Products
        public const string ProductsDownloadCsv = "permissions.products.download_csv";
        public const string ProductsEdit = "permissions.products.edit";
        public const string ProductsImport = "permissions.products.import";
        public const string ProductsView = "permissions.products.view";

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

        // Suppliers
        public const string SuppliersCreate = "permissions.suppliers.create";
        public const string SuppliersDownloadCsv = "permissions.suppliers.download_csv";
        public const string SuppliersEdit = "permissions.suppliers.edit";
        public const string SuppliersView = "permissions.suppliers.view";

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
