using IdentityService.Controllers.Dto.Permission;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace IdentityService.Services.Interfaces
{
    public interface IPermissionService
    {
        /// <summary>
        /// Gets a user's GLOBAL permissions only — resolved from their
        /// cross-tenant UserTenantRole assignment (TenantId = null), if any.
        /// Does NOT include permissions from any tenant-specific role the user
        /// holds — callers that need a specific tenant's permissions must use
        /// GetUserPermissionsForTenantAsync(userId, tenantId) instead.
        /// </summary>
        Task<IEnumerable<string>> GetUserPermissionsAsync(string userId);

        /// <summary>
        /// Clears cached permissions for a user (call this when roles change)
        /// </summary>
        //void ClearUserPermissionsCache(string userId);

        /// <summary>
        /// Get all defined permissions in the system
        /// </summary>
        Task<List<PermissionResponse>> GetAllPermissionsAsync();

        /// <summary>
        /// Get permissions filtered by specific functional area
        /// </summary>
        Task<List<PermissionResponse>> GetPermissionsByAreaAsync(string area);

        /// <summary>
        /// Get a single permission by its unique key
        /// </summary>
        Task<PermissionResponse> GetPermissionByKeyAsync(string permissionKey);

        /// <summary>
        /// Get a list of all unique permission areas (categories)
        /// </summary>
        Task<List<string>> GetUniqueAreasAsync();

        /// <summary>
        /// Check if user has at least one role with IsCrossTenant enabled
        /// </summary>
        Task<bool> UserHasCrossTenantRoleAsync(string userId);

        /// <summary>
        /// Gets a user's permissions at a specific tenant — the union of their
        /// tenant-specific role (if any) and their global/cross-tenant role (if any),
        /// resolved via UserTenantRole. This is what makes permissions actually vary
        /// per tenant, instead of returning the same global set for every tenant.
        /// </summary>
        Task<IEnumerable<string>> GetUserPermissionsForTenantAsync(string userId, string tenantId);

        /// <summary>
        /// Gets the union of a user's permissions across EVERY role they hold —
        /// every tenant they belong to, plus their global role if any. For coarse
        /// "does this user have this permission at all" checks where no specific
        /// tenant is known (e.g. policy-gated actions whose target tenant comes
        /// from the request body, not the route). Prefer
        /// GetUserPermissionsForTenantAsync when a specific tenant is known.
        /// </summary>
        Task<IEnumerable<string>> GetUserPermissionsAcrossAllTenantsAsync(string userId);
    }
}