using IdentityService.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.VisualStudio.Web.CodeGenerators.Mvc.Templates.Blazor;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace IdentityService.Repositories.Interfaces
{
    public interface IRoleRepository
    {
        Task<List<ApplicationRole>> GetActiveRolesAsync();
        Task<List<ApplicationRole>> GetRolesAsync();
        /// <summary>
        /// Create a new role in the system
        /// </summary>
        /// <returns> The created role (null if failed) </returns>
        Task<ApplicationRole> CreateRoleAsync(ApplicationRole newRole);

        /// <summary>
        /// Update an existing role
        /// </summary>
        Task<ApplicationRole> UpdateRoleAsync(ApplicationRole role);

        /// <summary>
        /// Get role by ID
        /// </summary>
        Task<ApplicationRole> GetRoleByIdAsync(string roleId);


        /// <summary>
        /// Get role by Name
        /// </summary>
        Task<ApplicationRole> GetRoleByNameAsync(string roleName);

        /// <summary>
        /// Check if role exists by name
        /// </summary>
        Task<bool> RoleExistsAsync(string roleName);

        /// <summary>
        /// Check if a hierarchy level is already in use by another role
        /// </summary>
        Task<bool> IsHierarchyLevelInUseAsync(int hierarchyLevel, string excludeRoleId = null);


        Task UpdateRolesAsync(IEnumerable<ApplicationRole> roles);

        //Task<bool> DeleteRoleAsync(string roleId);
        //Task<bool> ActivateRoleAsync(string roleId);
        //Task<bool> DeactivateRoleAsync(string roleId);
        //Task<bool> RoleExistsAsync(string roleName);
        //Task<bool> UpdateRoleHierarchyAsync(string roleId, int newHierarchyLevel);
    }
}
