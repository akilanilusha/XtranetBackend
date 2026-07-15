using IdentityService.Models;
using IdentityService.Repositories.Interfaces;
using IdentityService.Services.Interfaces;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace IdentityService.Services
{
    /// <summary>
    /// Service for checking user permissions with business rules (tenant access, role hierarchy)
    /// </summary>
    public class PermissionChecker : IPermissionChecker
    {
        private readonly IPermissionService _permissionService;
        private readonly IUserTenantRoleRepository _userTenantRoleRepository;
        private readonly IRoleManagementService _roleManagementService;
        private readonly ILogger<PermissionChecker> _logger;

        public PermissionChecker(
            IPermissionService permissionService,
            IUserTenantRoleRepository userTenantRoleRepository,
            IRoleManagementService roleManagementService,
            ILogger<PermissionChecker> logger)
        {
            _permissionService = permissionService ?? throw new ArgumentNullException(nameof(permissionService));
            _userTenantRoleRepository = userTenantRoleRepository ?? throw new ArgumentNullException(nameof(userTenantRoleRepository));
            _roleManagementService = roleManagementService ?? throw new ArgumentNullException(nameof(roleManagementService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// No tenant context here — this checks the user's GLOBAL permissions only
        /// (see PermissionService.GetUserPermissionsAsync).
        /// </summary>
        public async Task<bool> CanViewUsersAsync(string userId)
        {
            var permissions = await _permissionService.GetUserPermissionsAsync(userId);
            return permissions.Contains(Permissions.Users.View) ||
                   permissions.Contains(Permissions.Users.ViewAny);
        }

        public async Task<bool> CanCreateUserInTenantAsync(
            string userId,
            string userRole,
            string userTenants,
            string targetTenantId)
        {
            var permissions = await _permissionService.GetUserPermissionsForTenantAsync(userId, targetTenantId);
            var isCrossTenantRole = await _roleManagementService.IsCrossTenantRoleAsync(userRole);

            // Check if user has cross-tenant permission (.any)
            if (permissions.Contains(Permissions.Users.CreateAny) && isCrossTenantRole)
            {
                _logger.LogDebug("User {UserId} has CreateAny permission - can create in any tenant", userId);
                return true;
            }

            if (permissions.Contains(Permissions.Users.CreateAny) && !isCrossTenantRole)
            {
                _logger.LogWarning("User {UserId} has CreateAny permission but role {Role} is not cross-tenant. Falling back to tenant-scoped checks.", userId, userRole);
            }

            // Check if user has same-tenant permission
            if (permissions.Contains(Permissions.Users.Create))
            {
                // Verify the target tenant is one of the user's tenants
                var canAccess = (await _userTenantRoleRepository.GetRolesForUserAsync(userId, targetTenantId)).Any();
                if (canAccess)
                {
                    _logger.LogDebug("User {UserId} has Create permission for their tenant {TenantId}", userId, targetTenantId);
                    return true;
                }
                else
                {
                    _logger.LogWarning("User {UserId} has Create permission but tenant {TenantId} is not in their tenant list", userId, targetTenantId);
                    return false;
                }
            }

            _logger.LogWarning("User {UserId} lacks create permission for tenant {TenantId}", userId, targetTenantId);
            return false;
        }

        public async Task<bool> CanUpdateUserAsync(
            string userId,
            string userRole,
            string userTenants,
            string targetTenantId,
            string targetUserRole)
        {
            var permissions = await _permissionService.GetUserPermissionsForTenantAsync(userId, targetTenantId);
            var isCrossTenantRole = await _roleManagementService.IsCrossTenantRoleAsync(userRole);

            bool hasPermission = false;

            // Check if user has cross-tenant permission (.any)
            if (permissions.Contains(Permissions.Users.EditAny) && isCrossTenantRole)
            {
                _logger.LogDebug("User {UserId} has EditAny permission - can edit in any tenant", userId);
                hasPermission = true;
            }
            else if (permissions.Contains(Permissions.Users.EditAny) && !isCrossTenantRole)
            {
                _logger.LogWarning("User {UserId} has EditAny permission but role {Role} is not cross-tenant. Falling back to tenant-scoped checks.", userId, userRole);
            }
            else if (permissions.Contains(Permissions.Users.Edit))
            {
                // Verify the target tenant is one of the user's tenants
                var canAccess = (await _userTenantRoleRepository.GetRolesForUserAsync(userId, targetTenantId)).Any();
                if (canAccess)
                {
                    _logger.LogDebug("User {UserId} has Edit permission for their tenant {TenantId}", userId, targetTenantId);
                    hasPermission = true;
                }
                else
                {
                    _logger.LogWarning("User {UserId} has Edit permission but tenant {TenantId} is not in their tenant list", userId, targetTenantId);
                }
            }

            if (!hasPermission)
            {
                _logger.LogWarning("User {UserId} lacks edit permission for tenant {TenantId}", userId, targetTenantId);
                return false;
            }

            // Check role hierarchy - can only manage users with lower hierarchy roles
            if (!await _roleManagementService.CanRoleManageRoleAsync(userRole, targetUserRole))
            {
                _logger.LogWarning("User {UserId} (role: {UserRole}) cannot update user with role {TargetRole} due to hierarchy",
                    userId, userRole, targetUserRole);
                return false;
            }

            return true;
        }

        public async Task<bool> CanDeactivateUserAsync(
            string userId,
            string userRole,
            string userTenants,
            string targetTenantId,
            string targetUserRole)
        {
            var permissions = await _permissionService.GetUserPermissionsForTenantAsync(userId, targetTenantId);
            var isCrossTenantRole = await _roleManagementService.IsCrossTenantRoleAsync(userRole);

            bool hasPermission = false;

            // Check if user has cross-tenant permission (.any)
            if (permissions.Contains(Permissions.Users.DeactivateAny) && isCrossTenantRole)
            {
                _logger.LogDebug("User {UserId} has DeactivateAny permission - can deactivate in any tenant", userId);
                hasPermission = true;
            }
            else if (permissions.Contains(Permissions.Users.DeactivateAny) && !isCrossTenantRole)
            {
                _logger.LogWarning("User {UserId} has DeactivateAny permission but role {Role} is not cross-tenant. Falling back to tenant-scoped checks.", userId, userRole);
            }
            else if (permissions.Contains(Permissions.Users.Deactivate))
            {
                // Verify the target tenant is one of the user's tenants
                var canAccess = (await _userTenantRoleRepository.GetRolesForUserAsync(userId, targetTenantId)).Any();
                if (canAccess)
                {
                    _logger.LogDebug("User {UserId} has Deactivate permission for their tenant {TenantId}", userId, targetTenantId);
                    hasPermission = true;
                }
                else
                {
                    _logger.LogWarning("User {UserId} has Deactivate permission but tenant {TenantId} is not in their tenant list", userId, targetTenantId);
                }
            }

            if (!hasPermission)
            {
                _logger.LogWarning("User {UserId} lacks deactivate permission for tenant {TenantId}", userId, targetTenantId);
                return false;
            }

            // Check role hierarchy - can only manage users with lower hierarchy roles
            if (!await _roleManagementService.CanRoleManageRoleAsync(userRole, targetUserRole))
            {
                _logger.LogWarning("User {UserId} (role: {UserRole}) cannot deactivate user with role {TargetRole} due to hierarchy",
                    userId, userRole, targetUserRole);
                return false;
            }

            return true;
        }

        public async Task<bool> CanAccessUserInTenantAsync(
            string userId,
            string userRole,
            string userTenants,
            string targetTenantId)
        {
            var permissions = await _permissionService.GetUserPermissionsForTenantAsync(userId, targetTenantId);

            // Check if user has cross-tenant permission (.any)
            // Note: .any permissions are only returned if user has IsCrossTenant role
            if (permissions.Contains(Permissions.Users.ViewAny))
            {
                _logger.LogDebug("User {UserId} has ViewAny permission - can view users in any tenant", userId);
                return true;
            }

            // Check if user has same-tenant permission
            if (permissions.Contains(Permissions.Users.View))
            {
                // Verify the user has a UserTenantRole assignment covering this tenant
                var canAccess = (await _userTenantRoleRepository.GetRolesForUserAsync(userId, targetTenantId)).Any();
                if (canAccess)
                {
                    _logger.LogDebug("User {UserId} has View permission for their tenant {TenantId}", userId, targetTenantId);
                    return true;
                }
                else
                {
                    _logger.LogWarning("User {UserId} has View permission but no role assignment at tenant {TenantId}", userId, targetTenantId);
                    return false;
                }
            }

            _logger.LogWarning("User {UserId} lacks view permission for tenant {TenantId}", userId, targetTenantId);
            return false;
        }
    }
}