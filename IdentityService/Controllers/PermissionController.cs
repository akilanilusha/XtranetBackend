using IdentityService.Controllers.Dto.Permission;
using IdentityService.Models;
using IdentityService.Services.Interfaces; // Change 1: Import Service Interface
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace IdentityService.Controllers
{
    [ApiController]
    [Route("v0/[controller]")]
    [Authorize(AuthenticationSchemes = "Bearer")]
    public class PermissionsController : ControllerBase
    {
        // Change 2: Use Service instead of DbContext
        private readonly IPermissionService _permissionService;
        private readonly IRoleManagementService _roleManagementService;
        private readonly ILogger<PermissionsController> _logger;

        public PermissionsController(
            IPermissionService permissionService, // Change 3: Inject Service
            IRoleManagementService roleManagementService,
            ILogger<PermissionsController> logger)
        {
            _permissionService = permissionService ?? throw new ArgumentNullException(nameof(permissionService));
            _roleManagementService = roleManagementService ?? throw new ArgumentNullException(nameof(roleManagementService));
            _logger = logger;
        }

        // Get all permissions
        [HttpGet]
        [Authorize(Policy = "CanViewRoles")]
        [ProducesResponseType(typeof(List<PermissionResponse>), 200)]
        [ProducesResponseType(401)]
        [ProducesResponseType(500)]
        public async Task<IActionResult> GetAllPermissions()
        {
            try
            {
                // Change 4: Call Service method instead of direct DB query
                var permissions = await _permissionService.GetAllPermissionsAsync();

                _logger.LogInformation("Retrieved {Count} permissions", permissions.Count);
                return Ok(permissions);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving permissions");
                return StatusCode(500, new { error = "Internal server error" });
            }
        }

        // Route: GET /v0/permissions/me/tenant/{tenantId}
        [HttpGet("me/tenant/{tenantId}")]
        [Authorize]
        [ProducesResponseType(typeof(List<string>), 200)]
        public async Task<IActionResult> GetMyPermissionsForTenant(string tenantId)
        {
            try
            {
                // 1. Extract the User ID from the token securely
                var userId = User.FindFirst("sub")?.Value
                             ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

                if (string.IsNullOrEmpty(userId))
                {
                    _logger.LogWarning("Cannot find User ID in token.");
                    return Unauthorized(new { error = "User ID missing in token." });
                }

                // 2. Check if this is a cross-tenant request
                var validTenantsClaim = User.FindFirst(AppClaims.ValidTenants)?.Value;
                var isCrossTenantRequest = false;

                if (!string.IsNullOrEmpty(validTenantsClaim))
                {
                    try
                    {
                        var validTenantIds = JsonConvert.DeserializeObject<List<string>>(validTenantsClaim) ?? new List<string>();

                        // Defensive fix: Unpack double-serialized arrays (e.g. "[\"guid\"]") from older corrupted registrations
                        var cleanedTenantIds = new List<string>();
                        foreach (var id in validTenantIds)
                        {
                            var cleanId = id?.Trim();
                            if (string.IsNullOrEmpty(cleanId)) continue;

                            if (cleanId.StartsWith("[") && cleanId.EndsWith("]"))
                            {
                                try
                                {
                                    var innerIds = JsonConvert.DeserializeObject<List<string>>(cleanId);
                                    if (innerIds != null)
                                    {
                                        cleanedTenantIds.AddRange(innerIds);
                                    }
                                }
                                catch
                                {
                                    cleanedTenantIds.Add(cleanId);
                                }
                            }
                            else
                            {
                                cleanedTenantIds.Add(cleanId);
                            }
                        }

                        // Using StringComparer.OrdinalIgnoreCase prevents case-sensitive GUID mismatch errors.
                        isCrossTenantRequest = !cleanedTenantIds.Contains(tenantId, StringComparer.OrdinalIgnoreCase);
                    }
                    catch (Exception ex)
                    {
                        // Fallback: if the claim is a plain string (legacy format) instead of a JSON array,
                        // treat the raw value as a single tenant ID and compare directly.
                        _logger.LogWarning(ex, "Failed to parse valid_tenant_ids claim as JSON array. Falling back to plain string comparison.");
                        isCrossTenantRequest = !string.Equals(validTenantsClaim.Trim(), tenantId, StringComparison.OrdinalIgnoreCase);
                    }
                }

                // 3. If it's a cross-tenant request, verify user has a cross-tenant role
                if (isCrossTenantRequest)
                {
                    var hasCrossTenantRole = await _permissionService.UserHasCrossTenantRoleAsync(userId);
                    if (!hasCrossTenantRole)
                    {
                        _logger.LogWarning("User {UserId} attempted cross-tenant access to {TenantId} without cross-tenant role", userId, tenantId);
                        return Forbid("Cross-tenant access requires a role with IsCrossTenant enabled.");
                    }
                    _logger.LogInformation("User {UserId} accessing tenant {TenantId} with cross-tenant role", userId, tenantId);
                }

                // 4. Get and return permissions for this specific tenant (resolves the
                // tenant-specific role + global role union — see PermissionService)
                var permissions = await _permissionService.GetUserPermissionsForTenantAsync(userId, tenantId);
                return Ok(permissions);
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error getting permissions.");
                return StatusCode(500, new { error = "Internal server error" });
            }
        }

        // Get permissions by functional area
        [HttpGet("by-area/{area}")]
        [Authorize(Policy = "CanViewRoles")]
        [ProducesResponseType(typeof(List<PermissionResponse>), 200)]
        [ProducesResponseType(401)]
        [ProducesResponseType(404)]
        [ProducesResponseType(500)]
        public async Task<IActionResult> GetPermissionsByArea(string area)
        {
            try
            {
                // Change 5: Call Service method
                var permissions = await _permissionService.GetPermissionsByAreaAsync(area);

                if (!permissions.Any())
                {
                    _logger.LogWarning("No permissions found for area: {Area}", area);
                    return NotFound(new { error = $"No permissions found for area: {area}" });
                }

                _logger.LogInformation("Retrieved {Count} permissions for area: {Area}", permissions.Count, area);
                return Ok(permissions);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving permissions for area: {Area}", area);
                return StatusCode(500, new { error = "Internal server error" });
            }
        }

        // Get a specific permission by key
        [HttpGet("{permissionKey}")]
        [Authorize(Policy = "CanViewRoles")]
        [ProducesResponseType(typeof(PermissionResponse), 200)]
        [ProducesResponseType(401)]
        [ProducesResponseType(404)]
        [ProducesResponseType(500)]
        public async Task<IActionResult> GetPermissionByKey(string permissionKey)
        {
            try
            {
                // Change 6: Call Service method
                var permission = await _permissionService.GetPermissionByKeyAsync(permissionKey);

                if (permission == null)
                {
                    _logger.LogWarning("Permission not found: {PermissionKey}", permissionKey);
                    return NotFound(new { error = $"Permission not found: {permissionKey}" });
                }

                _logger.LogInformation("Retrieved permission: {PermissionKey}", permissionKey);
                return Ok(permission);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving permission: {PermissionKey}", permissionKey);
                return StatusCode(500, new { error = "Internal server error" });
            }
        }

        [HttpGet("user/{userId}")]
        [Authorize(Policy = "CanViewRoles")]
        [ProducesResponseType(typeof(List<string>), 200)]
        public async Task<IActionResult> GetUserPermissions(string userId)
        {
            try
            {
                var permissions = await _permissionService.GetUserPermissionsAsync(userId);
                return Ok(permissions);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving permissions for user: {UserId}", userId);
                return StatusCode(500, new { error = "Internal server error" });
            }
        }

        // Get all unique functional areas
        [HttpGet("areas")]
        [Authorize(Policy = "CanViewRoles")]
        [ProducesResponseType(typeof(List<string>), 200)]
        [ProducesResponseType(401)]
        [ProducesResponseType(500)]
        public async Task<IActionResult> GetAreas()
        {
            try
            {
                // Change 7: Call Service method
                var areas = await _permissionService.GetUniqueAreasAsync();

                _logger.LogInformation("Retrieved {Count} functional areas", areas.Count);
                return Ok(areas);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving functional areas");
                return StatusCode(500, new { error = "Internal server error" });
            }
        }
    }
}

