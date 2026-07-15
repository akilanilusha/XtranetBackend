using IdentityService.Controllers.Dto.PasswordReset;
using IdentityService.Models;
using IdentityService.Repositories.Interfaces;
using IdentityService.Services.Interfaces;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace IdentityService.Services
{
    public class EmailVerificationService : IEmailVerificationService
    {
        private readonly IUserRepository _userRepository;
        private readonly IUrlTokenService _urlTokenService;
        private readonly ILogger<EmailVerificationService> _logger;

        public EmailVerificationService(
            IUserRepository userRepository,
            IUrlTokenService urlTokenService,
            ILogger<EmailVerificationService> logger)
        {
            _userRepository = userRepository;
            _urlTokenService = urlTokenService;
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Confirms a user's email address using a verification token
        /// </summary>
        public async Task<CommonResponse> ConfirmEmailAsync(string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                _logger.LogWarning("ConfirmEmailAsync called with null or empty token");
                return new CommonResponse
                {
                    Success = false,
                    Message = "Invalid confirmation token"
                };
            }

            try
            {
                // Verify the token is valid
                bool isVerified = await _urlTokenService.VerifyTokenAsync(token);
                if (!isVerified)
                {
                    _logger.LogWarning("Email confirmation token verification failed");
                    return new CommonResponse
                    {
                        Success = false,
                        Message = "Invalid or expired confirmation token"
                    };
                }

                // Extract username from token
                var decodedData = _urlTokenService.DecodeTokenWithUserName(token);

                if (string.IsNullOrEmpty(decodedData.UserName))
                {
                    _logger.LogWarning("Invalid token format in email confirmation request");
                    return new CommonResponse
                    {
                        Success = false,
                        Message = "Invalid token format"
                    };
                }

                // Find the user
                var user = await _userRepository.FindByNameAsync(decodedData.UserName);
                if (user == null)
                {
                    _logger.LogWarning("User not found during email confirmation: {Username}", decodedData.UserName);
                    return new CommonResponse
                    {
                        Success = false,
                        Message = "User not found"
                    };
                }

                // Confirm the email
                user.EmailConfirmed = true;

                // Update the user
                var updateResult = await _userRepository.UpdateUserAsync(user);
                if (!updateResult.Succeeded)
                {
                    _logger.LogWarning("Failed to confirm email for user {Username}, Errors: {Errors}",
                        user.UserName, string.Join(", ", updateResult.Errors.Select(e => e.Description)));

                    return new CommonResponse
                    {
                        Success = false,
                        Message = "Failed to confirm email: " + string.Join(", ", updateResult.Errors.Select(e => e.Description))
                    };
                }

                _logger.LogInformation("Email confirmed successfully for user {Username}", user.UserName);
                return new CommonResponse
                {
                    Success = true,
                    Message = "Email confirmed successfully"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred during email confirmation");
                throw new InvalidOperationException("An error occurred during email confirmation", ex);
            }
        }
    }
}