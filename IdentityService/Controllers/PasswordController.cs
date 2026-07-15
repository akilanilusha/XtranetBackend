using IdentityServer4;
using IdentityServer4.Extensions;
using IdentityService.Controllers.Dto.PasswordReset;
using IdentityService.Services.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace IdentityService.Controllers
{
    [Route("v0/[controller]")]
    [ApiController]
    public class PasswordController : ControllerBase
    {
        private readonly IPasswordService _passwordService;
        private readonly ILogger<PasswordController> _logger;

        public PasswordController(
            IPasswordService passwordResetService,
            ILogger<PasswordController> logger)
        {
            _passwordService = passwordResetService;
            _logger = logger;
        }

        [HttpPost("request")]
        public async Task<IActionResult> RequestPasswordReset([FromBody] PasswordRestRequest request)
        {
            try
            {
                var result = await _passwordService.RequestPasswordResetAsync(request);

                if (result == null || !result.Success)
                {
                    return BadRequest(result);
                }
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError("An error occurred while processing the password reset request.");
                return StatusCode(500, new CommonResponse
                {
                    Message = ex.Message,
                    Success = false
                });
            }
        }

        [HttpPost("reset")]
        public async Task<IActionResult> ResetPassword([FromBody] PasswordSetupReques request)
        {
            try
            {
                var result = await _passwordService.ProcessPasswordOperationAsync(request);
                if (result == null || !result.Success)
                {
                    return BadRequest(result);
                }
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError("An error occurred while resetting the password: {Message}", ex.Message);
                return StatusCode(500, new CommonResponse
                {
                    Message = "An error occurred while processing the password reset.",
                    Success = false
                });
            }
        }

        [HttpPost("setup")]
        public async Task<IActionResult> SetupPassword([FromBody] PasswordSetupReques request)
        {
            try
            {
                var result = await _passwordService.ProcessPasswordOperationAsync(request);
                if (result == null || !result.Success)
                {
                    return BadRequest(result);
                }
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError("An error occurred while resetting the password: {Message}", ex.Message);
                return StatusCode(500, new CommonResponse
                {
                    Message = "An error occurred while processing the password reset.",
                    Success = false
                });
            }
        }

        [HttpPost("change")]
        [ProducesResponseType(typeof(CommonResponse), 200)]
        [ProducesResponseType(400)]
        [ProducesResponseType(401)] // Added 401 for clarity
        [ProducesResponseType(500)]
        [Authorize(AuthenticationSchemes = "Bearer")]
        public async Task<IActionResult> ChangePassword([FromBody] PasswordChangeRequest request)
        {
            var userId = User.FindFirst("sub")?.Value
                         ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userId))
            {
                _logger.LogWarning("Subject ID not found in claims");
                return Unauthorized(new { error = "Invalid user context" });
            }

            if (request == null)
            {
                _logger.LogWarning("Password change request is null");
                return BadRequest(new { error = "Invalid request" });
            }

            try
            {
                var response = await _passwordService.ChangePasswordAsync(request, userId);
                if (!response.Success)
                {
                    _logger.LogWarning("Password change failed for user: {UserId}. Message: {Message}", userId, response.Message);
                    return BadRequest(response);
                }
                _logger.LogInformation("Password changed successfully for user: {UserId}", userId);
                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error changing password for user: {UserId}", userId);
                return StatusCode(500, new { error = "Internal server error" });
            }
        }
    }
}
