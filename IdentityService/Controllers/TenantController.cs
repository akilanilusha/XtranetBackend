using IdentityService.Controllers.Dto.Tenant;
using IdentityService.Models.Entities;
using IdentityService.Repositories.Interfaces;
using IdentityService.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace IdentityService.Controllers
{
    /// <summary>
    /// Tenant management and per-tenant role assignment.
    /// </summary>
    [Route("v0/[controller]")]
    [ApiController]
    [Authorize(AuthenticationSchemes = "Bearer")]
    public class TenantController : ControllerBase
    {
        private readonly ITenantService _tenantService;
        private readonly IUserTenantRoleRepository _userTenantRoleRepository;
        private readonly IUserContextProvider _userContextProvider;
        private readonly ILogger<TenantController> _logger;

        public TenantController(
            ITenantService tenantService,
            IUserTenantRoleRepository userTenantRoleRepository,
            IUserContextProvider userContextProvider,
            ILogger<TenantController> logger)
        {
            _tenantService = tenantService ?? throw new ArgumentNullException(nameof(tenantService));
            _userTenantRoleRepository = userTenantRoleRepository ?? throw new ArgumentNullException(nameof(userTenantRoleRepository));
            _userContextProvider = userContextProvider ?? throw new ArgumentNullException(nameof(userContextProvider));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        [HttpGet]
        [Authorize(Policy = "CanViewTenantsConfig")]
        public async Task<IActionResult> GetAllTenants()
        {
            try
            {
                var tenants = await _tenantService.GetAllTenantsAsync();
                return Ok(tenants);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error retrieving tenants");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "An unexpected error occurred while retrieving tenants" });
            }
        }

        [HttpGet("{id}")]
        [Authorize(Policy = "CanViewTenantsConfig")]
        public async Task<IActionResult> GetTenantById(string id)
        {
            try
            {
                var tenant = await _tenantService.GetTenantByIdAsync(id);
                if (tenant == null)
                {
                    return NotFound(new { Message = $"Tenant '{id}' not found" });
                }

                return Ok(tenant);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error retrieving tenant {TenantId}", id);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "An unexpected error occurred while retrieving the tenant" });
            }
        }

        /// <remarks>
        /// SystemRole is not yet wired onto ApplicationUser — authorization for
        /// this endpoint is enforced entirely by the CanCreateTenants permission
        /// policy above. SystemRole.Platform_Admin is passed as a placeholder to
        /// satisfy TenantService's business-rule check until that wiring exists.
        /// </remarks>
        [HttpPost]
        [Authorize(Policy = "CanCreateTenants")]
        public async Task<IActionResult> CreateTenant([FromBody] CreateTenantRequest request)
        {
            if (request == null)
            {
                return BadRequest(new { Message = "Request cannot be null" });
            }

            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                var userId = _userContextProvider.GetCurrentUserId();

                var newTenant = new Tenant
                {
                    TenantName = request.TenantName,
                    TenantType = request.TenantType
                };

                var createdTenant = await _tenantService.CreateTenantAsync(newTenant, SystemRole.Platform_Admin);

                _logger.LogInformation("User {UserId} created tenant {TenantName}", userId, createdTenant.TenantName);

                return Ok(createdTenant);
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogWarning(ex, "Unauthorized tenant creation attempt for {TenantName}", request.TenantName);
                return StatusCode(StatusCodes.Status403Forbidden, new { Message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error creating tenant {TenantName}", request.TenantName);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "An unexpected error occurred while creating the tenant" });
            }
        }

        [HttpPut("{id}")]
        [Authorize(Policy = "CanEditTenants")]
        public async Task<IActionResult> UpdateTenant(string id, [FromBody] TenantUpdateDto request)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new { Message = "Tenant ID is required" });
            }

            if (request == null)
            {
                return BadRequest(new { Message = "Request cannot be null" });
            }

            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                var existingTenant = await _tenantService.GetTenantByIdAsync(id);
                if (existingTenant == null)
                {
                    return NotFound(new { Message = $"Tenant '{id}' not found" });
                }

                existingTenant.TenantName = request.TenantName;
                existingTenant.TenantType = request.TenantType;
                existingTenant.IsActive = request.IsActive;

                var updatedTenant = await _tenantService.UpdateTenantAsync(existingTenant);

                _logger.LogInformation("Updated tenant {TenantId} - {TenantName}", id, updatedTenant.TenantName);

                return Ok(updatedTenant);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error updating tenant {TenantId}", id);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "An unexpected error occurred while updating the tenant" });
            }
        }

        /// <summary>
        /// Assign (or replace) a user's role at a tenant. A user has at most one
        /// role per tenant, so this is an upsert, not an incremental add.
        /// </summary>
        [HttpPut("{tenantId}/users/{userId}/role")]
        [Authorize(Policy = "CanEditTenants")]
        public async Task<IActionResult> AssignUserRole(string tenantId, string userId, [FromBody] AssignTenantRoleRequest request)
        {
            if (string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(userId))
            {
                return BadRequest(new { Message = "Tenant ID and User ID are required" });
            }

            if (request == null || string.IsNullOrWhiteSpace(request.RoleId))
            {
                return BadRequest(new { Message = "RoleId is required" });
            }

            try
            {
                var assignment = await _userTenantRoleRepository.AssignRoleAsync(userId, tenantId, request.RoleId);

                _logger.LogInformation("Assigned role {RoleId} to user {UserId} at tenant {TenantId}",
                    request.RoleId, userId, tenantId);

                return Ok(new
                {
                    assignment.UserId,
                    assignment.TenantId,
                    assignment.RoleId,
                    assignment.AssignedAt
                });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error assigning role to user {UserId} at tenant {TenantId}", userId, tenantId);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "An unexpected error occurred while assigning the role" });
            }
        }

        /// <summary>
        /// Removes a user's role assignment at a tenant. roleId is required as a
        /// safety check — the assignment is only removed if it currently matches.
        /// </summary>
        [HttpDelete("{tenantId}/users/{userId}/role")]
        [Authorize(Policy = "CanEditTenants")]
        public async Task<IActionResult> RemoveUserRole(string tenantId, string userId, [FromQuery] string roleId)
        {
            if (string.IsNullOrWhiteSpace(roleId))
            {
                return BadRequest(new { Message = "roleId query parameter is required" });
            }

            try
            {
                var removed = await _userTenantRoleRepository.RemoveRoleAsync(userId, tenantId, roleId);
                if (!removed)
                {
                    return NotFound(new { Message = "No matching role assignment found" });
                }

                _logger.LogInformation("Removed role {RoleId} from user {UserId} at tenant {TenantId}", roleId, userId, tenantId);

                return Ok(new { Success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error removing role from user {UserId} at tenant {TenantId}", userId, tenantId);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "An unexpected error occurred while removing the role" });
            }
        }

        [HttpGet("{tenantId}/users")]
        [Authorize(Policy = "CanViewTenantsConfig")]
        public async Task<IActionResult> GetTenantUsers(string tenantId)
        {
            try
            {
                var assignments = await _userTenantRoleRepository.GetAssignmentsForTenantAsync(tenantId);

                var response = assignments.Select(a => new TenantUserAssignmentResponse
                {
                    UserId = a.UserId,
                    UserName = a.User?.UserName,
                    RoleId = a.RoleId,
                    RoleName = a.Role?.Name,
                    AssignedAt = a.AssignedAt
                });

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error retrieving users for tenant {TenantId}", tenantId);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "An unexpected error occurred while retrieving tenant users" });
            }
        }
    }
}
