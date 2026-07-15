using IdentityService.Controllers.Dto.PasswordReset;
using IdentityService.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace IdentityService.Controllers
{
    [Route("v0/[controller]")]
    [ApiController]
    public class EmailVerificationController : ControllerBase
    {
        private readonly IEmailVerificationService _emailVerificationService;
        private readonly ILogger<EmailVerificationController> _logger;

        public EmailVerificationController(
            IEmailVerificationService emailVerificationService,
            ILogger<EmailVerificationController> logger)
        {
            _emailVerificationService = emailVerificationService;
            _logger = logger;
        }

        /// <summary>
        /// Confirms a user's email address
        /// </summary>
        /// <param name="token">The verification token</param>
        [HttpGet("confirm/{token}")]
        [ProducesResponseType(typeof(CommonResponse), 200)]
        [ProducesResponseType(typeof(CommonResponse), 400)]
        [ProducesResponseType(500)]
        public async Task<IActionResult> ConfirmEmail(string token)
        {
            try
            {
                if (string.IsNullOrEmpty(token))
                {
                    return BadRequest(new CommonResponse
                    {
                        Success = false,
                        Message = "Verification token is required"
                    });
                }

                var result = await _emailVerificationService.ConfirmEmailAsync(token);

                if (!result.Success)
                {
                    return BadRequest(result);
                }

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred during email confirmation");
                return StatusCode(500, new CommonResponse
                {
                    Success = false,
                    Message = "An error occurred during email confirmation"
                });
            }
        }
    }
}