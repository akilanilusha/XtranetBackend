namespace IdentityService.Authorization
{
    /// <summary>
    /// Contains all policy names used in the IdentityService service.
    /// </summary>
    public static class PolicyConstants
    {
        // Accounts
        public const string CanSwitchAccounts = "CanSwitchAccounts";

        // Adapters
        public const string CanActiveStatusAdapters = "CanActiveStatusAdapters";
        public const string CanConfigureAdapters = "CanConfigureAdapters";
        public const string CanEditAdapters = "CanEditAdapters";
        public const string CanSyncAdapters = "CanSyncAdapters";
        public const string CanViewAdapters = "CanViewAdapters";

        // Attributes
        public const string CanCreateAttributes = "CanCreateAttributes";
        public const string CanDeleteAttributes = "CanDeleteAttributes";
        public const string CanEditAttributes = "CanEditAttributes";
        public const string CanViewAttributes = "CanViewAttributes";

        // Availability
        public const string CanSearchAvailability = "CanSearchAvailability";

        // Cancellation Requests
        public const string CanCreateCancellationRequests = "CanCreateCancellationRequests";
        public const string CanDeleteCancellationRequests = "CanDeleteCancellationRequests";
        public const string CanEditCancellationRequests = "CanEditCancellationRequests";
        public const string CanViewCancellationRequests = "CanViewCancellationRequests";

        // Dashboard
        public const string CanViewDashboard = "CanViewDashboard";

        // New Orders
        public const string CanCreateNewOrders = "CanCreateNewOrders";
        public const string CanViewNewOrders = "CanViewNewOrders";

        // Order Management
        public const string CanDownloadOrdersCsv = "CanDownloadOrdersCsv";
        public const string CanEditOrders = "CanEditOrders";
        public const string CanViewOrders = "CanViewOrders";

        // Product Categories
        public const string CanDownloadProductCategoriesCsv = "CanDownloadProductCategoriesCsv";
        public const string CanEditProductCategories = "CanEditProductCategories";
        public const string CanViewProductCategories = "CanViewProductCategories";

        // Products
        public const string CanDownloadProductsCsv = "CanDownloadProductsCsv";
        public const string CanEditProducts = "CanEditProducts";
        public const string CanImportProducts = "CanImportProducts";
        public const string CanViewProducts = "CanViewProducts";

        // Reports
        public const string CanDownloadReportsCsv = "CanDownloadReportsCsv";
        public const string CanViewReports = "CanViewReports";

        // Roles
        public const string CanCreateRoles = "CanCreateRoles";
        public const string CanDeactivateRoles = "CanDeactivateRoles";
        public const string CanEditRoles = "CanEditRoles";
        public const string CanViewRoles = "CanViewRoles";

        // Settings
        public const string CanEditSettings = "CanEditSettings";
        public const string CanViewSettings = "CanViewSettings";

        // Suppliers
        public const string CanCreateSuppliers = "CanCreateSuppliers";
        public const string CanDownloadSuppliersCsv = "CanDownloadSuppliersCsv";
        public const string CanEditSuppliers = "CanEditSuppliers";
        public const string CanViewSuppliers = "CanViewSuppliers";

        // Tenants
        public const string CanCreateTenants = "CanCreateTenants";
        public const string CanEditTenants = "CanEditTenants";
        public const string CanViewTenantsConfig = "CanViewTenantsConfig";

        // Users
        public const string CanCreateUsers = "CanCreateUsers";
        public const string CanDeactivateUsers = "CanDeactivateUsers";
        public const string CanEditUsers = "CanEditUsers";
        public const string CanViewUsers = "CanViewUsers";

        //Healthcheck
        public const string CanViewHealthCheck = "CanViewHealthCheck";
    }
}
