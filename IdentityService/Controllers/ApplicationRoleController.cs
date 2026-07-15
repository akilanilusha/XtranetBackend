using IdentityService.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace IdentityService.Controllers
{
    [Route("v0/[controller]")]
    [ApiController]
    [Authorize(AuthenticationSchemes = "Bearer")]
    public class ApplicationRoleController : ControllerBase
    {
        private readonly IRoleManagementService _roleManagementService;
        private readonly ILogger<ApplicationRoleController> _logger;

        public ApplicationRoleController(IRoleManagementService roleManagementService, ILogger<ApplicationRoleController> logger)
        {
            _roleManagementService = roleManagementService;
            _logger = logger;
        }

        /// <summary>
        /// Check if a manager role can manage a target role (used during user creation/editing)
        /// No additional authorization needed - user creation permission is checked in the calling controller
        /// </summary>
        [HttpPost("check-permission")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> CanManageRole([FromQuery] string managerRole, [FromQuery] string targetRole)
        {
            try
            {
                var canManage = await _roleManagementService.CanRoleManageRoleAsync(managerRole, targetRole);
                return Ok(new { CanManage = canManage });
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
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error creating user");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { Message = "An unexpected error occurred" });
            }
        }
    }
}
