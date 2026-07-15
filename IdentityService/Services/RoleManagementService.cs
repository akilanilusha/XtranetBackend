using IdentityService.Controllers.Dto.Role;
using IdentityService.Models;
using IdentityService.Models.Entities;
using IdentityService.Repositories.Interfaces;
using IdentityService.Services.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace IdentityService.Services
{
    public class RoleManagementService : IRoleManagementService
    {
        private readonly IRoleRepository _roleRepository;
        private readonly IMemoryCache _cache;
        private readonly ILogger<RoleManagementService> _logger;
        private static readonly string CacheKey = "AllApplicationRoles";
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(15);

        public RoleManagementService(
            IRoleRepository roleRepository,
            IMemoryCache cache,
            ILogger<RoleManagementService> logger)
        {
            _roleRepository = roleRepository ?? throw new ArgumentNullException(nameof(roleRepository));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }



        public async Task<bool> CanRoleManageRoleAsync(string managerRole, string targetRole)
        {
            var roles = await GetAllActiveRolesAsync();

            var manager = roles.FirstOrDefault(r => r.Name.Equals(managerRole, StringComparison.OrdinalIgnoreCase));
            var target = roles.FirstOrDefault(r => r.Name.Equals(targetRole, StringComparison.OrdinalIgnoreCase));

            if (manager == null || target == null)
            {
                _logger.LogWarning("Cannot determine role management capability. ManagerRole={ManagerRole}, TargetRole={TargetRole}",
                    managerRole, targetRole);
                return false;
            }

            var canManage = manager.HierarchyLevel <= target.HierarchyLevel;

            _logger.LogDebug("Role management check: {ManagerRole} (level {ManagerLevel}) managing {TargetRole} (level {TargetLevel}): {Result}",
                managerRole, manager.HierarchyLevel, targetRole, target.HierarchyLevel, canManage);

            return canManage;
        }

        public async Task<IEnumerable<ApplicationRole>> GetRolesAssignableByAsync(string roleName)
        {
            var roles = await GetAllActiveRolesAsync();
            var role = roles.FirstOrDefault(r => r.Name.Equals(roleName, StringComparison.OrdinalIgnoreCase));

            if (role == null)
            {
                return Enumerable.Empty<ApplicationRole>();
            }

            return roles
                .Where(r => r.IsAssignable &&
                            r.HierarchyLevel > role.HierarchyLevel &&
                            !r.Name.Equals(Constants.SuperAdmin, StringComparison.OrdinalIgnoreCase))
                .OrderBy(r => r.HierarchyLevel);
        }

        public async Task<bool> IsCrossTenantRoleAsync(string roleName)
        {
            var roles = await GetAllActiveRolesAsync();
            var role = roles.FirstOrDefault(r => r.Name.Equals(roleName, StringComparison.OrdinalIgnoreCase));
            return role?.IsCrossTenant ?? false;
        }

        /// <summary>
        /// Create a new role and clear cache (legacy method)
        /// </summary>
        public async Task<ApplicationRole> CreateNewRoleAsync(ApplicationRole newRole)
        {
            if (newRole == null)
            {
                _logger.LogInformation("Role creation failed: newRole is null");
                throw new ArgumentNullException(nameof(newRole));
            }

            // Check if hierarchy level is already in use
            if (await _roleRepository.IsHierarchyLevelInUseAsync(newRole.HierarchyLevel))
            {
                throw new InvalidOperationException(
                    $"Hierarchy level {newRole.HierarchyLevel} is already assigned to another role. Each role must have a unique hierarchy level.");
            }

            var createdRole = await _roleRepository.CreateRoleAsync(newRole);
            // Invalidate cache
            _cache.Remove(CacheKey);
            _logger.LogInformation("Created new role: {RoleName}", newRole.Name);
            return createdRole;
        }

        /// <summary>
        /// Get all roles from database (both active and inactive) 
        /// </summary>
        public async Task<List<RoleDto>> GetAllRolesAsync()
        {
            var roles = await _roleRepository.GetRolesAsync();

            _logger.LogDebug("Loaded {RoleCount} roles from database", roles.Count);

            return roles.Select(MapToRoleResponse).ToList();
        }


        public async Task<ApplicationRole> GetRoleByNameAsync(string roleName)
        {
            var role = await _roleRepository.GetRoleByNameAsync(roleName);

            _logger.LogDebug($"Loaded role infomation Rolename: {roleName}");

            return role;
        }

        /// <summary>
        /// Update role by Id and clear cache : display name, description
        /// </summary>
        /// <param name="RoleName"></param>
        /// <param name="updatedRole"></param>
        /// <returns>ApplicationRole</returns>
        public async Task<ApplicationRole> UpdateRoleByIdAsync(string roleName, RoleUpdateDto updatedRole)
        {
            if (string.IsNullOrWhiteSpace(roleName))
            {
                throw new ArgumentException("Role ID cannot be null or empty", nameof(roleName));
            }

            if (updatedRole == null)
            {
                throw new ArgumentNullException(nameof(updatedRole), "Updated role data cannot be null");
            }

            // Get existing role
            var existingRole = await _roleRepository.GetRoleByNameAsync(roleName);
            if (existingRole == null)
            {
                throw new InvalidOperationException($"Role with ID '{roleName}' not found");
            }

            // Update only allowed properties 
            existingRole.DisplayName = updatedRole.DisplayName ?? existingRole.DisplayName;
            existingRole.Description = updatedRole.Description ?? existingRole.Description;
            if (updatedRole.IsAssignable != existingRole.IsAssignable)
            {
                existingRole.IsAssignable = updatedRole.IsAssignable;

            }
            if (updatedRole.IsCrossTenant != existingRole.IsCrossTenant)
            {
                existingRole.IsCrossTenant = updatedRole.IsCrossTenant;
            }
            if (updatedRole.HierarchyLevel >= 0)
            {
                // Check if hierarchy level is already in use
                if (await _roleRepository.IsHierarchyLevelInUseAsync(updatedRole.HierarchyLevel, existingRole.Id))
                {
                    throw new InvalidOperationException(
                        $"Hierarchy level {updatedRole.HierarchyLevel} is already assigned to another role. Each role must have a unique hierarchy level.");
                }
                existingRole.HierarchyLevel = updatedRole.HierarchyLevel;

            }
            else
            {
                throw new InvalidOperationException("Hierachy level must be greater than zero");
            }

            var updatedRoleEntity = await _roleRepository.UpdateRoleAsync(existingRole);

            // Invalidate cache
            _cache.Remove(CacheKey);

            _logger.LogInformation("Updated role: {RoleId} - {RoleName}", roleName, existingRole.Name);

            return updatedRoleEntity;
        }

        public async Task<bool> UpdateRoleHierarchyAsync(List<UpdateRoleHierarchyRequest> request)
        {
            var roles = await GetAllActiveRolesAsync();

            // Filter out roles with HierarchyLevel != 0
            roles = roles.Where(r => r.HierarchyLevel != 0).ToList();
            var count = roles.Count;

            if (request.Count != count)
            {
                throw new InvalidOperationException("The number of roles provided does not match the number of active roles.");
            }

            // List to hold roles that need updating
            var rolesToUpdate = new List<ApplicationRole>();

            // LOOP: Validation AND Preparation
            foreach (var item in request)
            {
                if (item.NewHierarchyLevel <= 0)
                {
                    throw new InvalidOperationException(
                        $"Invalid hierarchy level '{item.NewHierarchyLevel}' for role '{item.Name}'. It must be greater than 0.");
                }

                var role = roles.FirstOrDefault(r => r.Name == item.Name);
                if (role == null)
                {
                    throw new InvalidOperationException($"Role with Name '{item.Name}' not found.");
                }

                // Update the property in memory
                role.HierarchyLevel = item.NewHierarchyLevel;

                // Add to our list to be saved later
                rolesToUpdate.Add(role);
            }

            _logger.LogInformation("Updating hierarchy for {Count} roles", rolesToUpdate.Count);

            // BULK UPDATE: Save everything in one go (outside the loop)
            // You need to add this method to your repository (see Step 2 & 3 below)
            await _roleRepository.UpdateRolesAsync(rolesToUpdate);

            // Invalidate cache after all updates
            _cache.Remove(CacheKey);

            _logger.LogInformation("Successfully updated hierarchy for {Count} roles", request.Count);

            return true;
        }

        /// <summary>
        /// Deactivate a role (set IsActive = false)
        /// </summary>
        public async Task<ApplicationRole> DeactivateRoleAsync(string roleName, RoleActivationRequest activationState)
        {
            if (string.IsNullOrWhiteSpace(roleName))
            {
                throw new ArgumentException("Role name cannot be null or empty", nameof(roleName));
            }

            // Get existing role
            var existingRole = await _roleRepository.GetRoleByNameAsync(roleName);
            if (existingRole == null)
            {
                throw new InvalidOperationException($"Role with name '{roleName}' not found");
            }

            // Check if already in the same activation state
            if (existingRole.IsActive == activationState.IsActive)
            {
                throw new InvalidOperationException($"Role '{existingRole.Name}' is already {(activationState.IsActive ? "active" : "inactive")}");
            }

            // Deactivate the role
            existingRole.IsActive = activationState.IsActive;

            var updatedRole = await _roleRepository.UpdateRoleAsync(existingRole);

            // Invalidate cache
            _cache.Remove(CacheKey);

            _logger.LogInformation("Deactivated role: {RoleName}", existingRole.Name);

            return updatedRole;
        }

        /// <summary>
        /// Get all roles from database (cached for performance)
        /// </summary>
        private async Task<List<ApplicationRole>> GetAllActiveRolesAsync()
        {
            if (_cache.TryGetValue(CacheKey, out List<ApplicationRole> cachedRoles))
            {
                return cachedRoles;
            }

            var roles = await _roleRepository.GetActiveRolesAsync();

            _cache.Set(CacheKey, roles, CacheDuration);

            _logger.LogDebug("Loaded {RoleCount} active roles from database", roles.Count);

            return roles;
        }


        /// <summary>
        /// Map ApplicationRole entity to RoleDto DTO
        /// </summary>
        private RoleDto MapToRoleResponse(ApplicationRole role)
        {
            return new RoleDto
            {
                Id = role.Id,
                Name = role.Name,
                DisplayName = role.DisplayName,
                Description = role.Description,
                HierarchyLevel = role.HierarchyLevel,
                IsCrossTenant = role.IsCrossTenant,
                IsAssignable = role.IsAssignable,
                IsActive = role.IsActive,
                CreatedAt = role.CreatedAt,
                UpdatedAt = role.UpdatedAt
            };
        }
    }
}