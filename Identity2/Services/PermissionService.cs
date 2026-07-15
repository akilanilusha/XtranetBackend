using Identity2.Controllers.Dto.Permission;
using Identity2.Models;
using Identity2.Models.Entities;
using Identity2.Repositories.Interfaces;
using Identity2.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Identity2.Services
{
    /// <summary>
    /// Service for loading and caching user permissions from roles
    /// </summary>
    public class PermissionService : IPermissionService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly IMemoryCache _cache;
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(15);
        private readonly IPermissionRepository _repository;

        public PermissionService(
            UserManager<ApplicationUser> userManager,
            RoleManager<ApplicationRole> roleManager,
            IMemoryCache cache,
            IPermissionRepository repository)
        {
            _userManager = userManager ?? throw new ArgumentNullException(nameof(userManager));
            _roleManager = roleManager ?? throw new ArgumentNullException(nameof(roleManager));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        }

        /// <summary>
        /// Gets all permissions for a user by loading role claims from database
        /// Results are cached for 15 minutes to improve performance
        /// IMPORTANT: .any permissions are only included if the role has IsCrossTenant = true
        /// </summary>
        public async Task<IEnumerable<string>> GetUserPermissionsAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId)) return new List<string>();

            // 1. Caching Logic (Service Responsibility)
            var cacheKey = $"user_permissions_{userId}";
            //if (_cache.TryGetValue(cacheKey, out IEnumerable<string> cachedPermissions))
            //{
            //    return cachedPermissions;
            //}

            // 2. Get user and their role
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return new List<string>();

            var userRoles = await _userManager.GetRolesAsync(user);
            if (!userRoles.Any()) return new List<string>();

            // 3. Get permissions from each role and filter based on IsCrossTenant
            var allPermissions = new HashSet<string>();

            foreach (var roleName in userRoles)
            {
                var role = await _roleManager.FindByNameAsync(roleName);
                if (role == null) continue;

                var roleClaims = await _roleManager.GetClaimsAsync(role);

                foreach (var claim in roleClaims)
                {
                    if (claim.Type == "permission")
                    {
                        var permission = claim.Value;

                        // Filter: Only include .any permissions if role has IsCrossTenant = true
                        if (permission.EndsWith(".any", StringComparison.OrdinalIgnoreCase))
                        {
                            if (role.IsCrossTenant)
                            {
                                allPermissions.Add(permission);
                            }
                            // else: Skip .any permissions from non-cross-tenant roles
                        }
                        else
                        {
                            // Regular permissions (without .any) are always included
                            allPermissions.Add(permission);
                        }
                    }
                }
            }

            // 4. Save to Cache
            _cache.Set(cacheKey, allPermissions, CacheDuration);

            return allPermissions;
        }






        /// <summary>
        /// Clears cached permissions for a user (call when roles or permissions change)
        /// </summary>
        //public void ClearUserPermissionsCache(string userId)
        //{
        //    if (!string.IsNullOrWhiteSpace(userId))
        //    {
        //        _cache.Remove($"user_permissions_{userId}");
        //    }
        //}

        public async Task<List<PermissionResponse>> GetAllPermissionsAsync()
        {
            var entities = await _repository.GetAllAsync();
            return entities.Select(MapToResponse).ToList();
        }

        public async Task<List<PermissionResponse>> GetPermissionsByAreaAsync(string area)
        {
            var entities = await _repository.GetByAreaAsync(area);
            return entities.Select(MapToResponse).ToList();
        }

        public async Task<PermissionResponse> GetPermissionByKeyAsync(string permissionKey)
        {
            var entity = await _repository.GetByKeyAsync(permissionKey);
            return entity == null ? null : MapToResponse(entity);
        }

        public async Task<List<string>> GetUniqueAreasAsync()
        {
            return await _repository.GetUniqueAreasAsync();
        }

        public async Task<bool> UserHasCrossTenantRoleAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId)) return false;

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return false;

            var userRoles = await _userManager.GetRolesAsync(user);

            foreach (var roleName in userRoles)
            {
                var role = await _roleManager.FindByNameAsync(roleName);
                if (role != null && role.IsCrossTenant)
                {
                    return true;
                }
            }

            return false;
        }

        public async Task<IEnumerable<string>> GetUserPermissionsForTenantAsync(string userId, bool isCrossTenantRequest)
        {
            if (string.IsNullOrWhiteSpace(userId)) return new List<string>();

            // If not a cross-tenant request, return all permissions
            if (!isCrossTenantRequest)
            {
                return await GetUserPermissionsAsync(userId);
            }

            // For cross-tenant requests, only return permissions from cross-tenant roles
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return new List<string>();

            var permissions = new HashSet<string>();
            var userRoles = await _userManager.GetRolesAsync(user);

            foreach (var roleName in userRoles)
            {
                var role = await _roleManager.FindByNameAsync(roleName);

                // Only include permissions from cross-tenant roles
                if (role != null && role.IsCrossTenant)
                {
                    var roleClaims = await _roleManager.GetClaimsAsync(role);
                    foreach (var claim in roleClaims)
                    {
                        if (claim.Type == "permission")
                        {
                            permissions.Add(claim.Value);
                        }
                    }
                }
            }

            return permissions;
        }

        // Helper method to map Entity -> DTO
        private static PermissionResponse MapToResponse(Permission p)
        {
            return new PermissionResponse
            {
                PermissionKey = p.PermissionKey,
                Area = p.Area,
                Action = p.Action,
                Description = p.Description
            };
        }
    }
}