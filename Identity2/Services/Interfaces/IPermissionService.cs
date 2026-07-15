using Identity2.Controllers.Dto.Permission;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Identity2.Services.Interfaces
{
    public interface IPermissionService
    {
        /// <summary>
        /// Gets all permissions for a user (from all their roles)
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
        /// Gets permissions for a user filtered by cross-tenant access
        /// If isCrossTenantRequest is true, only permissions from roles with IsCrossTenant=true are returned
        /// </summary>
        Task<IEnumerable<string>> GetUserPermissionsForTenantAsync(string userId, bool isCrossTenantRequest);
    }
}