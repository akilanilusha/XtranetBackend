using IdentityService.Controllers.Dto.Role;
using IdentityService.Models;
using IdentityService.Models.Entities;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace IdentityService.Services.Interfaces
{
    public interface IRoleManagementService
    {
        /// <summary>
        /// Check if managerRole can manage (create/edit/deactivate) users with targetRole
        /// </summary>
        Task<bool> CanRoleManageRoleAsync(string managerRole, string targetRole);

        /// <summary>
        /// Get all roles that can be assigned by the specified role
        /// </summary>
        Task<IEnumerable<ApplicationRole>> GetRolesAssignableByAsync(string roleName);

        /// <summary>
        /// Check if role has cross-tenant access
        /// </summary>
        Task<bool> IsCrossTenantRoleAsync(string roleName);

        /// <summary>
        /// Create a new role (with out any permissoin)
        /// </summary>
        Task<ApplicationRole> CreateNewRoleAsync(ApplicationRole newRole);

        /// <summary>
        /// Get all roles from database (cached for performance)
        /// </summary>
        Task<List<RoleDto>> GetAllRolesAsync();

        /// <summary>
        /// Get role info by role name
        /// </summary>
        /// <param name="roleName"></param>
        /// <returns></returns>
        Task<ApplicationRole> GetRoleByNameAsync(string roleName);

        /// <summary>
        /// Update Role by Id: display name, description
        /// </summary>
        /// <param name="roleId"></param>
        /// <param name="updatedRole"></param>
        /// <returns></returns>
        Task<ApplicationRole> UpdateRoleByIdAsync(string roleId, RoleUpdateDto updatedRole);

        Task<bool> UpdateRoleHierarchyAsync(List<UpdateRoleHierarchyRequest> request);

        /// <summary>
        /// Deactivate a role (set IsActive = false)
        /// </summary>
        Task<ApplicationRole> DeactivateRoleAsync(string roleName, RoleActivationRequest activationState);
    }
}
