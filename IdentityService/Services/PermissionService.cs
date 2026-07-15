using IdentityService.Controllers.Dto.Permission;
using IdentityService.Models;
using IdentityService.Models.Entities;
using IdentityService.Repositories.Interfaces;
using IdentityService.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace IdentityService.Services
{
    /// <summary>
    /// Service for loading and caching user permissions from roles
    /// </summary>
    public class PermissionService : IPermissionService
    {
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly IUserTenantRoleRepository _userTenantRoleRepository;
        private readonly IMemoryCache _cache;
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(15);
        private readonly IPermissionRepository _repository;

        public PermissionService(
            RoleManager<ApplicationRole> roleManager,
            IUserTenantRoleRepository userTenantRoleRepository,
            IMemoryCache cache,
            IPermissionRepository repository)
        {
            _roleManager = roleManager ?? throw new ArgumentNullException(nameof(roleManager));
            _userTenantRoleRepository = userTenantRoleRepository ?? throw new ArgumentNullException(nameof(userTenantRoleRepository));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        }

        /// <summary>
        /// Gets a user's GLOBAL permissions only — resolved from their
        /// cross-tenant UserTenantRole assignment (TenantId = null), if any.
        /// Does NOT include permissions from any tenant-specific role the user
        /// holds — use GetUserPermissionsForTenantAsync(userId, tenantId) for that.
        /// </summary>
        public async Task<IEnumerable<string>> GetUserPermissionsAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId)) return new List<string>();

            var roles = await _userTenantRoleRepository.GetRolesForUserAsync(userId, null);
            return await ResolvePermissionsAsync(roles);
        }

        /// <summary>
        /// Union of permission claims from the given roles. ".any" permissions
        /// are only included for roles with IsCrossTenant = true.
        /// </summary>
        private async Task<HashSet<string>> ResolvePermissionsAsync(IEnumerable<ApplicationRole> roles)
        {
            var allPermissions = new HashSet<string>();

            foreach (var role in roles)
            {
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

        /// <summary>
        /// Whether the user holds a global (TenantId = null) role flagged IsCrossTenant.
        /// </summary>
        public async Task<bool> UserHasCrossTenantRoleAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId)) return false;

            var globalRoles = await _userTenantRoleRepository.GetRolesForUserAsync(userId, null);
            return globalRoles.Any(r => r.IsCrossTenant);
        }

        /// <summary>
        /// Gets a user's permissions at a specific tenant — the union of their
        /// tenant-specific role (if any) and their global role (if any). This is
        /// what makes permissions actually vary per tenant, instead of returning
        /// the same global set regardless of which tenant was asked about.
        /// </summary>
        public async Task<IEnumerable<string>> GetUserPermissionsForTenantAsync(string userId, string tenantId)
        {
            if (string.IsNullOrWhiteSpace(userId)) return new List<string>();

            var roles = await _userTenantRoleRepository.GetRolesForUserAsync(userId, tenantId);
            return await ResolvePermissionsAsync(roles);
        }

        /// <summary>
        /// Gets the union of a user's permissions across every role they hold —
        /// every tenant they belong to, plus their global role if any.
        /// </summary>
        public async Task<IEnumerable<string>> GetUserPermissionsAcrossAllTenantsAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId)) return new List<string>();

            var roles = await _userTenantRoleRepository.GetAllRolesForUserAsync(userId);
            return await ResolvePermissionsAsync(roles);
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