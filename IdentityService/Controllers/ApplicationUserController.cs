using IdentityService.Controllers.Dto.UserManage;
using IdentityService.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace IdentityService.Controllers
{
    /// <summary>
    /// Handles user management operations with role-based access control
    /// </summary>
    [Route("v0/[controller]")]
    [ApiController]
    [Authorize(AuthenticationSchemes = "Bearer")]
    public class ApplicationUserController : ControllerBase
    {
        private readonly IUserService _userService;
        private readonly IPermissionService _permissionService;
        private readonly IPermissionChecker _permissionChecker;
        private readonly IUserContextProvider _userContextProvider;
        private readonly ILogger<ApplicationUserController> _logger;
        private static readonly string CookieName = "_Host-rotate_token";

        public ApplicationUserController(
            IUserService userService,
            IPermissionService permissionService,
            IPermissionChecker permissionChecker,
            IUserContextProvider userContextProvider,
            ILogger<ApplicationUserController> logger)
        {
            _userService = userService ?? throw new ArgumentNullException(nameof(userService));
            _permissionService = permissionService ?? throw new ArgumentNullException(nameof(permissionService));
            _permissionChecker = permissionChecker ?? throw new ArgumentNullException(nameof(permissionChecker));
            _userContextProvider = userContextProvider ?? throw new ArgumentNullException(nameof(userContextProvider));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Create a new user
        /// </summary>
        /// 
        [HttpPost("create")]
        [Authorize(Policy = "CanCreateUsers")]
        [ProducesResponseType(typeof(UserCreateResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> Create([FromBody] UserCreateRequest request)
        {
            if (request == null)
            {
                return BadRequest("Request cannot be null");
            }

            try
            {
                var (userId, role, tenants) = await _userContextProvider.GetCurrentUserContextAsync();

                // Permission check: Can create users in this tenant?
                if (!await _permissionChecker.CanCreateUserInTenantAsync(userId, role, tenants, request.TenantId))
                {
                    _logger.LogWarning("User {UserId} denied creating user in tenant {TenantId}", userId, request.TenantId);
                    return StatusCode(StatusCodes.Status403Forbidden,
                        new { Message = "You do not have permission to create users in this tenant" });
                }

                var response = await _userService.CreateAsync(request, role, tenants);

                _logger.LogInformation("User created: {UserId} by {CreatedBy}", response.UserId, userId);

                return Ok(response);
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogWarning(ex, "Unauthorized user creation attempt");
                return StatusCode(StatusCodes.Status403Forbidden, new { ex.Message });
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Invalid argument in user creation");
                return BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Invalid operation during user creation");
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error creating user");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "An unexpected error occurred" });
            }
        }

        /// <summary>
        /// Get all users with pagination (filtered by tenant access)
        /// </summary>
        [HttpGet]
        [Authorize(Policy = "CanViewUsers")]
        [ProducesResponseType(typeof(PaginatedUsersResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<PaginatedUsersResponse>> GetAllUsers(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            try
            {
                var (userId, role, tenants) = await _userContextProvider.GetCurrentUserContextAsync();

                // Permission check: Can view users?
                if (!await _permissionChecker.CanViewUsersAsync(userId))
                {
                    _logger.LogWarning("User {UserId} denied viewing users", userId);
                    return StatusCode(StatusCodes.Status403Forbidden,
                        new { Message = "You do not have permission to view users" });
                }

                string currentTenantId = null;
                if (Request.Headers.TryGetValue("Cenium-Tenant-Id", out var tenantIdValues))
                {
                    currentTenantId = tenantIdValues.ToString();
                }

                var result = await _userService.GetAllUsersAsync(page, pageSize, userId, role, tenants, userId, currentTenantId);
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving users");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "Failed to retrieve users" });
            }
        }

        /// <summary>
        /// Get a user by ID (tenant access validated)
        /// </summary>
        [HttpGet("{userId}")]
        [Authorize(Policy = "CanViewUsers")]
        [ProducesResponseType(typeof(UsersResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetById(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return BadRequest("UserId is required");
            }

            try
            {
                var currentUserId = _userContextProvider.GetCurrentUserId();

                // Permission check: Can view users?
                if (!await _permissionChecker.CanViewUsersAsync(currentUserId))
                {
                    _logger.LogWarning("User {UserId} denied viewing user details", currentUserId);
                    return StatusCode(StatusCodes.Status403Forbidden,
                        new { Message = "You do not have permission to view users" });
                }

                var user = await _userService.GetUserByIdAsync(userId);
                if (user == null)
                {
                    return NotFound();
                }

                var (_, role, tenants) = await _userContextProvider.GetCurrentUserContextAsync();

                // Tenant validation: Can access this specific user?
                if (!await _permissionChecker.CanAccessUserInTenantAsync(currentUserId, role, tenants, user.TenantId))
                {
                    _logger.LogWarning("User {UserId} denied accessing user in tenant {TenantId}",
                        currentUserId, user.TenantId);
                    return StatusCode(StatusCodes.Status403Forbidden,
                        new { Message = "You do not have permission to access this user" });
                }

                return Ok(user);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving user {UserId}", userId);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "Failed to retrieve user" });
            }
        }

        /// <summary>
        /// Update an existing user (tenant access validated + role hierarchy enforced)
        /// </summary>
        [HttpPut("{userId}")]
        [Authorize(Policy = "CanEditUsers")]
        [ProducesResponseType(typeof(UserUpdateResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> Update(string userId, [FromBody] UserUpdateRequest request)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return BadRequest("UserId is required");
            }

            if (request == null)
            {
                return BadRequest("Request cannot be null");
            }

            try
            {
                var existingUser = await _userService.GetUserByIdAsync(userId);
                if (existingUser == null)
                {
                    return NotFound("User not found");
                }

                var (currentUserId, role, tenants) = await _userContextProvider.GetCurrentUserContextAsync();

                // Admin CANNOT update SuperAdmin or OneTripAdmin
                // SuperAdmin CANNOT update OneTripAdmin
                if (!await _permissionChecker.CanUpdateUserAsync(currentUserId, role, tenants, existingUser.TenantId, existingUser.Role))
                {
                    _logger.LogWarning("User {UserId} (role: {Role}) denied updating user {TargetUserId} (role: {TargetRole})",
                        currentUserId, role, userId, existingUser.Role);
                    return StatusCode(StatusCodes.Status403Forbidden,
                        new { Message = $"You cannot update users with role '{existingUser.Role}'" });
                }

                var response = await _userService.UpdateUserByIdAsync(userId, request);

                //// Clear permissions cache if role changed
                //if (!string.IsNullOrEmpty(request.Role) && request.Role != existingUser.Role)
                //{
                //    _permissionService.ClearUserPermissionsCache(userId);
                //}

                _logger.LogInformation("User {UserId} updated by {UpdatedBy}", userId, currentUserId);
                return Ok(response);
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Invalid argument updating user {UserId}", userId);
                return BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Invalid operation updating user {UserId}", userId);
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating user {UserId}", userId);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "Failed to update user" });
            }
        }

        /// <summary>
        /// Get all available roles (filtered for tenant admins)
        /// </summary>
        [HttpGet("roles")]
        [Authorize(Policy = "CanViewUsers")]
        [ProducesResponseType(typeof(System.Collections.Generic.List<RoleResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetRoles()
        {
            try
            {
                var allRoles = await _userService.GetRoleNamesAsync();
                var role = _userContextProvider.GetCurrentUserRole();

                var filteredRoles = await _userService.FilterRolesByPermissionAsync(allRoles, role);
                return Ok(filteredRoles);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving roles");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "Failed to retrieve roles" });
            }
        }

        /// <summary>
        /// Get all available tenants (filtered by access)
        /// </summary>
        [HttpGet("tenants")]
        //[Authorize(Policy = "CanViewTenants")]
        [ProducesResponseType(typeof(System.Collections.Generic.List<TenantResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetTenants()
        {
            try
            {
                var allTenants = await _userService.GetTenantsAsync();
                var (userId, role, tenants) = await _userContextProvider.GetCurrentUserContextAsync();

                var filteredTenants = await _userService.FilterTenantsByAccessAsync(allTenants, userId, role, tenants);
                return Ok(filteredTenants);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving tenants");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "Failed to retrieve tenants" });
            }
        }

        /// <summary>
        /// Filter users by multiple criteria with pagination (tenant access applied)
        /// </summary>
        [HttpPost("filter")]
        [Authorize(Policy = "CanViewUsers")]
        [ProducesResponseType(typeof(PaginatedUsersResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<PaginatedUsersResponse>> FilterUsers([FromBody] UserFilterRequest request)
        {
            if (request == null)
            {
                return BadRequest("Request cannot be null");
            }

            try
            {
                var (userId, role, tenants) = await _userContextProvider.GetCurrentUserContextAsync();

                // Permission check: Can view users?
                if (!await _permissionChecker.CanViewUsersAsync(userId))
                {
                    _logger.LogWarning("User {UserId} denied filtering users", userId);
                    return StatusCode(StatusCodes.Status403Forbidden,
                        new { Message = "You do not have permission to view users" });
                }

                request.Page = request.Page < 1 ? 1 : request.Page;
                request.PageSize = request.PageSize < 1 ? 20 : request.PageSize;

                var result = await _userService.FilterUsersAsync(request, userId, role, tenants);
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error filtering users");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "Failed to filter users" });
            }
        }

        /// <summary>
        /// Update user account activation status (tenant access validated)
        /// </summary>
        [HttpPatch("{userId}/activation")]
        [Authorize(Policy = "CanDeactivateUsers")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> UpdateUserAccountActivation(
            string userId,
            [FromBody] UpdateUserAccountActivationRequest request)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return BadRequest("UserId is required");
            }

            if (request == null)
            {
                return BadRequest("Request cannot be null");
            }

            try
            {
                var user = await _userService.GetUserByIdAsync(userId);
                if (user == null)
                {
                    return NotFound("User not found");
                }

                var (currentUserId, role, tenants) = await _userContextProvider.GetCurrentUserContextAsync();

                // Permission check with role hierarchy validation
                if (!await _permissionChecker.CanDeactivateUserAsync(currentUserId, role, tenants, user.TenantId, user.Role))
                {
                    _logger.LogWarning("User {UserId} denied deactivating user {TargetUserId}",
                        currentUserId, userId);
                    return StatusCode(StatusCodes.Status403Forbidden,
                        new { Message = "You do not have permission to modify this user's activation status" });
                }

                var refreshTokenKey = Request.Cookies[CookieName];
                var result = await _userService.UpdateUserAccountActivation(userId, request, refreshTokenKey);

                //if (!request.status)
                //{
                //    _permissionService.ClearUserPermissionsCache(userId);
                //}

                return Ok(new { Success = result });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Invalid operation updating activation status");
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating activation status");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "Failed to update user activation status" });
            }
        }
        /// <summary>
        /// Soft delete an inactive user (tenant access validated)
        /// </summary>
        [HttpDelete("{userId}")]
        [Authorize(Policy = "CanDeactivateUsers")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> DeleteUser(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return BadRequest("UserId is required");
            }

            try
            {
                var user = await _userService.GetUserByIdAsync(userId);
                if (user == null)
                {
                    return NotFound("User not found");
                }

                var (currentUserId, role, tenants) = await _userContextProvider.GetCurrentUserContextAsync();

                // Permission check with role hierarchy validation (using CanDeactivateUser as deletion requires same access level)
                if (!await _permissionChecker.CanDeactivateUserAsync(currentUserId, role, tenants, user.TenantId, user.Role))
                {
                    _logger.LogWarning("User {UserId} denied deleting user {TargetUserId}",
                        currentUserId, userId);
                    return StatusCode(StatusCodes.Status403Forbidden,
                        new { Message = "You do not have permission to delete this user" });
                }

                var result = await _userService.SoftDeleteUserAsync(userId, currentUserId, role, tenants);

                return Ok(new { Success = result });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Invalid operation deleting user");
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting user");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "Failed to delete user" });
            }
        }
    }
}