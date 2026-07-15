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
    public class UrlTokenController : ControllerBase
    {
        private readonly IUrlTokenService _urlTokenService;
        private readonly ILogger<UrlTokenController> _logger;

        public UrlTokenController(
            IUrlTokenService tokenService,
            ILogger<UrlTokenController> logger)
        {
            _urlTokenService = tokenService;
            _logger = logger;
        }

        [HttpPost("verify")]
        public async Task<IActionResult> VerifyToken([FromBody] TokenVerifyRequest request)
        {
            try
            {
                var isValid = await _urlTokenService.VerifyTokenAsync(request.EncodedString);

                if (!isValid)
                {
                    return BadRequest(new CommonResponse
                    {
                        Message = "Invalid token or user name.",
                        Success = false
                    });
                }

                return Ok(new CommonResponse
                {
                    Message = "Token is valid.",
                    Success = true
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while verifying the token: {Message}", ex.Message);
                return StatusCode(500, new CommonResponse
                {
                    Message = "An error occurred while verifying the token.",
                    Success = false
                });
            }
        }
    }
}