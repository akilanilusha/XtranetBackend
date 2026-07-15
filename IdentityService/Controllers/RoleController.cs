using IdentityService.Controllers.Dto.Role;
using IdentityService.Models;
using IdentityService.Models.Entities;
using IdentityService.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace IdentityService.Controllers
{
    /// <summary>
    /// Handles role management operations with permission-based access control
    /// </summary>
    [Route("v0/[controller]")]
    [ApiController]
    [Authorize(AuthenticationSchemes = "Bearer")]
    public class RoleController : ControllerBase
    {
        private readonly IRoleManagementService _roleManagementService;
        private readonly IUserContextProvider _userContextProvider;
        private readonly IUserService _userService;
        private readonly ILogger<RoleController> _logger;

        public RoleController(
            IRoleManagementService roleManagementService,
            IUserContextProvider userContextProvider,
            IUserService userService,
            ILogger<RoleController> logger)
        {
            _roleManagementService = roleManagementService ?? throw new ArgumentNullException(nameof(roleManagementService));
            _userContextProvider = userContextProvider ?? throw new ArgumentNullException(nameof(userContextProvider));
            _userService = userService ?? throw new ArgumentNullException(nameof(userService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Create a new role without permissions
        /// </summary>
        /// Only users with sufficient hierarchy level can create new roles.
        /// The new role's hierarchy level must be higher (less privileged) than the creator's level.
        /// </remarks>
        [HttpPost("create")]
        [Authorize(Policy = "CanCreateRoles")]
        [ProducesResponseType(typeof(ApplicationRole), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> CreateRole([FromBody] ApplicationRole request)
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
                var (userId, currentRole, tenants) = await _userContextProvider.GetCurrentUserContextAsync();

                _logger.LogInformation("User {UserId} with role {Role} attempting to create role {RoleName}",
                    userId, currentRole, request.Name);

                var response = await _roleManagementService.CreateNewRoleAsync(request);

                _logger.LogInformation("Role {RoleName} created successfully by user {UserId}",
                    response.Name, userId);

                return Ok(response);
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogWarning(ex, "Unauthorized role creation attempt for role {RoleName}", request.Name);
                return StatusCode(StatusCodes.Status403Forbidden, new { Message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Invalid operation during role creation for {RoleName}", request.Name);
                return BadRequest(new { Message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Invalid argument in role creation for {RoleName}", request.Name);
                return BadRequest(new { Message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error creating role {RoleName}", request.Name);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "An unexpected error occurred while creating the role" });
            }
        }


        [HttpGet]
        [Authorize(Policy = "CanViewRoles")]
        [ProducesResponseType(typeof(ApplicationRole), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetAllRoles()
        {
            try
            {
                var roles = await _roleManagementService.GetAllRolesAsync();
                return Ok(roles);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error retrieving roles");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "An unexpected error occurred while retrieving roles" });
            }

        }

        [HttpGet("{name}")]
        [Authorize(Policy = "CanViewRoles")]
        [ProducesResponseType(typeof(ApplicationRole), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetRoleByName(string name)
        {
            try
            {
                var role = await _roleManagementService.GetRoleByNameAsync(name);
                return Ok(role);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error retrieving role");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "An unexpected error occurred while retrieving role" });
            }

        }

        [HttpPut("{name}")]
        [Authorize(Policy = "CanEditRoles")]
        [ProducesResponseType(typeof(ApplicationRole), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> UpdateRole(string name, [FromBody] RoleUpdateDto request)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return BadRequest(new { Message = "Role ID is required" });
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
                var (userId, currentRole, tenants) = await _userContextProvider.GetCurrentUserContextAsync();

                _logger.LogInformation("User {UserId} with role {Role} attempting to update role {name}",
                    userId, currentRole, name);

                var updatedRole = await _roleManagementService.UpdateRoleByIdAsync(name, request);

                _logger.LogInformation("Role {name} - {RoleName} updated successfully by user {UserId}",
                    name, updatedRole.Name, userId);

                return Ok(updatedRole);
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Invalid operation during role update for {RoleId}", name);

                // Check if it's a "not found" error
                if (ex.Message.Contains("not found"))
                {
                    return NotFound(new { Message = ex.Message });
                }

                return BadRequest(new { Message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Invalid argument in role update for {name}", name);
                return BadRequest(new { Message = ex.Message });
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogWarning(ex, "Unauthorized role update attempt for {name}", name);
                return StatusCode(StatusCodes.Status403Forbidden, new { Message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error updating role {name}", name);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "An unexpected error occurred while updating the role" });
            }
        }


        [HttpPut("hierarchy")]
        [Authorize(Policy = "CanEditRoles")]
        public async Task<IActionResult> UpdateRoleHierarchy([FromBody] List<UpdateRoleHierarchyRequest> request)
        {
            if (request == null || request.Count == 0)
                return BadRequest(new { Message = "Request cannot be null or empty" });

            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var result = await _roleManagementService.UpdateRoleHierarchyAsync(request);

                return Ok(new { Success = result });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "An unexpected error occurred while updating the role hierarchy" });
            }
        }

        /// <summary>
        /// Deactivate a role (set IsActive = false)
        /// </summary>
        /// <remarks>
        /// Deactivates a role if no users are currently assigned to it.
        /// System roles cannot be deactivated.
        /// 
        /// Example request:
        /// 
        ///     PATCH /v0/Role/{roleName}/deactivate
        /// </remarks>
        [HttpPatch("{roleName}/deactivate")]
        [Authorize(Policy = "CanDeactivateRoles")]
        [ProducesResponseType(typeof(ApplicationRole), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> DeactivateRole(string roleName, [FromBody] RoleActivationRequest request)
        {
            if (string.IsNullOrWhiteSpace(roleName))
            {
                return BadRequest(new { Message = "Role name is required" });
            }

            try
            {
                var (userId, currentRole, tenants) = await _userContextProvider.GetCurrentUserContextAsync();

                _logger.LogInformation("User {UserId} with role {Role} attempting to deactivate role {RoleName}",
                    userId, currentRole, roleName);

                // Check if users are assigned to this role
                var usersWithRole = await _userService.GetUsersByRoleAsync(roleName);
                if (usersWithRole != null && usersWithRole.Count > 0)
                {
                    _logger.LogWarning("Cannot deactivate role {RoleName} - {Count} users are assigned to this role",
                        roleName, usersWithRole.Count);
                    return BadRequest(new
                    {
                        Message = $"Cannot deactivate role '{roleName}' because {usersWithRole.Count} user(s) are assigned to it. Please reassign these users to another role first.",
                        UserCount = usersWithRole.Count
                    });
                }

                var deactivatedRole = await _roleManagementService.DeactivateRoleAsync(roleName, request);

                _logger.LogInformation("Role {RoleName} deactivated successfully by user {UserId}",
                    roleName, userId);

                return Ok(deactivatedRole);
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Invalid operation during role deactivation for {RoleName}", roleName);

                if (ex.Message.Contains("not found"))
                {
                    return NotFound(new { Message = ex.Message });
                }

                return BadRequest(new { Message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Invalid argument in role deactivation for {RoleName}", roleName);
                return BadRequest(new { Message = ex.Message });
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogWarning(ex, "Unauthorized role deactivation attempt for {RoleName}", roleName);
                return StatusCode(StatusCodes.Status403Forbidden, new { Message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error deactivating role {RoleName}", roleName);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "An unexpected error occurred while deactivating the role" });
            }
        }
    }
}
