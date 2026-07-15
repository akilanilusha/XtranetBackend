using IdentityService.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace IdentityService.Infrastructure.Auth
{
    public class LocalPermissionHandler : AuthorizationHandler<UnifiedPermissionRequirement>
    {
        private readonly IPermissionService _permissionService;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ILogger<LocalPermissionHandler> _logger;

        public LocalPermissionHandler(
            IPermissionService permissionService,
            IHttpContextAccessor httpContextAccessor,
            ILogger<LocalPermissionHandler> logger)
        {
            _permissionService = permissionService;
            _httpContextAccessor = httpContextAccessor;
            _logger = logger;
        }

        protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, UnifiedPermissionRequirement requirement)
        {
            if (context.User.Identity?.IsAuthenticated != true)
            {
                _logger.LogWarning("User not authenticated");
                return;
            }

            var userId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                         ?? context.User.FindFirst("sub")?.Value;

            if (string.IsNullOrEmpty(userId))
            {
                _logger.LogWarning("UserId is null or empty");
                return;
            }

            // Resolve tenant context from the route (e.g. GET /v0/tenant/{tenantId}/...).
            // Most actions have no tenantId in the route — the target tenant comes from
            // the request body instead. For those, check across ALL the user's roles;
            // the controller's PermissionChecker verifies the specific target tenant
            // afterward. This is the coarse gate, not the fine-grained one.
            var routeTenantId = _httpContextAccessor.HttpContext?.Request.RouteValues["tenantId"] as string;

            var perms = string.IsNullOrEmpty(routeTenantId)
                ? await _permissionService.GetUserPermissionsAcrossAllTenantsAsync(userId)
                : await _permissionService.GetUserPermissionsForTenantAsync(userId, routeTenantId);

            var userPermissions = new HashSet<string>(perms, StringComparer.OrdinalIgnoreCase);

            _logger.LogInformation("Authorization check for user {UserId}, required permissions: [{RequiredPermissions}], user has: [{UserPermissions}]",
                userId,
                string.Join(", ", requirement.PossiblePermissions),
                string.Join(", ", userPermissions));

            foreach (var permission in requirement.PossiblePermissions)
            {
                // If user has "permissions.x.any" (or the requirement itself is the
                // ".any" variant and they have it), they pass immediately.
                var dynamicAnyPermission = $"{permission}.any";

                if (userPermissions.Contains(dynamicAnyPermission) ||
                   (permission.EndsWith(".any", StringComparison.OrdinalIgnoreCase) && userPermissions.Contains(permission)))
                {
                    _logger.LogInformation("Authorization SUCCEEDED for user {UserId} with .any permission", userId);
                    context.Succeed(requirement);
                    return;
                }

                if (userPermissions.Contains(permission))
                {
                    _logger.LogInformation("Authorization SUCCEEDED for user {UserId} with permission {Permission}", userId, permission);
                    context.Succeed(requirement);
                    return;
                }
            }

            _logger.LogWarning("Authorization FAILED for user {UserId}, required one of: [{RequiredPermissions}], user has: [{UserPermissions}]",
                userId,
                string.Join(", ", requirement.PossiblePermissions),
                string.Join(", ", userPermissions));
        }
    }
}
