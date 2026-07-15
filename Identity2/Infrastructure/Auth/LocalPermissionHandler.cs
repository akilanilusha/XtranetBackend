using Identity2.Models.Entities;
using Identity2.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Identity2.Infrastructure.Auth
{
    public class LocalPermissionHandler : AuthorizationHandler<UnifiedPermissionRequirement>
    {
        // Use PermissionService for consistent filtering of .any permissions based on IsCrossTenant
        private readonly IPermissionService _permissionService;
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ILogger<LocalPermissionHandler> _logger;

        public LocalPermissionHandler(
            IPermissionService permissionService,
            RoleManager<ApplicationRole> roleManager,
            UserManager<ApplicationUser> userManager,
            ILogger<LocalPermissionHandler> logger)
        {
            _permissionService = permissionService;
            _roleManager = roleManager;
            _userManager = userManager;
            _logger = logger;
        }

        protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, UnifiedPermissionRequirement requirement)
        {
            // 1. Validate User & Get IDs
            if (context.User.Identity?.IsAuthenticated != true)
            {
                _logger.LogWarning("User not authenticated");
                return;
            }

            var userId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                         ?? context.User.FindFirst("sub")?.Value;

            var userTenantId = context.User.FindFirst("tenant_id")?.Value;

            if (string.IsNullOrEmpty(userId))
            {
                _logger.LogWarning("UserId is null or empty");
                return;
            }

            // 2. Check if a target tenant is specified as resource (for manual authorization calls)
            string resourceTenantId = null;
            if (context.Resource is string targetTenant && !string.IsNullOrEmpty(targetTenant))
            {
                resourceTenantId = targetTenant;
            }

            // 3. Get user permissions (filtered by IsCrossTenant)
            // PermissionService automatically filters .any permissions based on role's IsCrossTenant flag
            var perms = await _permissionService.GetUserPermissionsAsync(userId);
            // Convert to case-insensitive HashSet for reliable comparisons
            HashSet<string> userPermissions = new HashSet<string>(perms, StringComparer.OrdinalIgnoreCase);

            _logger.LogInformation("Authorization check for user {UserId}, required permissions: [{RequiredPermissions}], user has: [{UserPermissions}]",
                userId,
                string.Join(", ", requirement.PossiblePermissions),
                string.Join(", ", userPermissions));

            // Fail-safe check: Bypasses check for global admin (OneTripAdmin role or has Switch accounts claim)
            var userRole = context.User.FindFirst("commerce_role")?.Value;
            if (string.Equals(userRole, "OneTripAdmin", StringComparison.OrdinalIgnoreCase) ||
                userPermissions.Contains("permissions.accounts.switch"))
            {
                _logger.LogInformation("Authorization SUCCEEDED for global administrator user {UserId}", userId);
                context.Succeed(requirement);
                return;
            }

            // 4. Check Logic
            foreach (var permission in requirement.PossiblePermissions)
            {
                // =========================================================
                // CHECK A: GLOBAL ACCESS (Super Admin)
                // =========================================================
                // If user has "permissions.users.view.any", they pass immediately.
                var dynamicAnyPermission = $"{permission}.any";

                if (userPermissions.Contains(dynamicAnyPermission) ||
                   (permission.EndsWith(".any", StringComparison.OrdinalIgnoreCase) && userPermissions.Contains(permission)))
                {
                    _logger.LogInformation("Authorization SUCCEEDED for user {UserId} with .any permission", userId);
                    context.Succeed(requirement);
                    return;
                }

                // =========================================================
                // CHECK B: SCOPED ACCESS (Standard Tenant Admin)
                // =========================================================
                if (userPermissions.Contains(permission))
                {
                    // [CRITICAL CHANGE FOR ATTRIBUTES]
                    // If the resource is NULL (which happens when using [Authorize]), 
                    // we APPROVE the request purely based on the permission string.
                    // We trust your Controller's '_permissionChecker' to handle the Tenant Security.
                    if (context.Resource == null)
                    {
                        _logger.LogInformation("Authorization SUCCEEDED for user {UserId} with permission {Permission} (resource is null)", userId, permission);
                        context.Succeed(requirement);
                        return;
                    }

                    // [STRICT CHECK]
                    // If you manually called _authorizationService.AuthorizeAsync(User, "tenant-id", ...)
                    // we verify the ID matches.
                    if (!string.IsNullOrEmpty(resourceTenantId))
                    {
                        if (string.Equals(userTenantId, resourceTenantId, StringComparison.OrdinalIgnoreCase))
                        {
                            _logger.LogInformation("Authorization SUCCEEDED for user {UserId} with permission {Permission} and matching tenant", userId, permission);
                            context.Succeed(requirement);
                            return;
                        }
                    }
                    else
                    {
                        // Resource is not null but no specific tenant check needed
                        _logger.LogInformation("Authorization SUCCEEDED for user {UserId} with permission {Permission} (no tenant restriction)", userId, permission);
                        context.Succeed(requirement);
                        return;
                    }
                }
            }

            _logger.LogWarning("Authorization FAILED for user {UserId}, required one of: [{RequiredPermissions}], user has: [{UserPermissions}]",
                userId,
                string.Join(", ", requirement.PossiblePermissions),
                string.Join(", ", userPermissions));
        }
    }
}