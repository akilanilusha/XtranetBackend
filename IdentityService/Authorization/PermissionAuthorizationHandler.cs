using IdentityService.Models;
using IdentityService.Models.Entities;
using IdentityService.Repositories.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace IdentityService.Authorization
{
    /// <summary>
    /// Handles PermissionRequirement. Note: no policy in Startup.cs currently adds
    /// a PermissionRequirement (they all use UnifiedPermissionRequirement, handled
    /// by Infrastructure/Auth/LocalPermissionHandler.cs), so this handler is not
    /// on the live authorization path today — kept correct in case that changes.
    /// </summary>
    public class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
    {
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly IUserTenantRoleRepository _userTenantRoleRepository;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ILogger<PermissionAuthorizationHandler> _logger;

        public PermissionAuthorizationHandler(
            RoleManager<ApplicationRole> roleManager,
            IUserTenantRoleRepository userTenantRoleRepository,
            IHttpContextAccessor httpContextAccessor,
            ILogger<PermissionAuthorizationHandler> logger)
        {
            _roleManager = roleManager;
            _userTenantRoleRepository = userTenantRoleRepository;
            _httpContextAccessor = httpContextAccessor;
            _logger = logger;
        }

        protected override async Task HandleRequirementAsync(
            AuthorizationHandlerContext context,
            PermissionRequirement requirement)
        {
            // Get user ID from claims (support both "sub" and NameIdentifier)
            var userId = context.User.FindFirst("sub")?.Value
                ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userId))
            {
                _logger.LogWarning("User ID not found in claims");
                return;
            }

            // Resolve tenant context from the route (e.g. GET /v0/tenant/{tenantId}/...).
            // Null when the action has no tenantId in its route — GetRolesForUserAsync
            // then resolves only the user's global role, same as before this fix for
            // that case (this handler doesn't have an "across all tenants" fallback
            // since it's not on the live path — see LocalPermissionHandler for that).
            var tenantId = _httpContextAccessor.HttpContext?.Request.RouteValues["tenantId"] as string;

            var roles = await _userTenantRoleRepository.GetRolesForUserAsync(userId, tenantId);

            foreach (var role in roles)
            {
                var roleClaims = await _roleManager.GetClaimsAsync(role);

                if (roleClaims.Any(c =>
                    c.Type == AppClaims.Permission &&
                    c.Value == requirement.Permission))
                {
                    _logger.LogDebug("User {UserId} has permission {Permission} via role {Role}",
                        userId, requirement.Permission, role.Name);
                    context.Succeed(requirement);
                    return;
                }
            }

            _logger.LogWarning("User {UserId} does not have permission {Permission}",
                userId, requirement.Permission);
        }
    }
}
