using IdentityService.Controllers.Dto.Email;
using IdentityService.Controllers.Dto.PasswordReset;
using IdentityService.Repositories.Interfaces;
using IdentityService.Services.Interfaces;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace IdentityService.Services
{
    public class PasswordService : IPasswordService
    {
        private readonly IUserRepository _userRepository;
        private readonly IEmailService _emailService;
        private readonly IUrlTokenService _urlTokenService;
        private readonly ILogger<PasswordService> _logger;

        public PasswordService(
            IUserRepository userRepository,
            IEmailService emailService,
            ILogger<PasswordService> logger,
            IUrlTokenService urlTokenService)
        {
            _userRepository = userRepository;
            _emailService = emailService;
            _logger = logger;
            _urlTokenService = urlTokenService;
        }

        public async Task<CommonResponse> RequestPasswordResetAsync(PasswordRestRequest request)
        {
            if (request == null || string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.ClientCallBackUrl))
            {
                _logger.LogWarning("Invalid password reset request data.");
                return new CommonResponse
                {
                    Message = "Invalid request data.",
                    Success = false
                };
            }

            try
            {
                var callBackUrl = _urlTokenService.GenerateEncodedUrlStringAsync(request.Email, request.ClientCallBackUrl).Result;

                var mailSendRequest = new MailRequest
                {
                    Email = request.Email,
                    Template = "PasswordResetTemplate",
                    Subject = "Reset your Onetrip password",
                    Placeholders = new Dictionary<string, string>
                    {
                        { "callbackUrl", callBackUrl }
                    }
                };

                var result = await _emailService.SendEmailAsync(mailSendRequest);

                if (!result.Success)
                {
                    _logger.LogError("Failed to send password reset email to {Email}", request.Email);
                    return new CommonResponse
                    {
                        Message = "Failed to send password reset email.",
                        Success = false
                    };
                }

                return new CommonResponse
                {
                    Message = "Password reset token generated successfully.",
                    Success = true,
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error in password reset request for {Email}", request.Email);
                throw new InvalidOperationException("An error occurred while processing the password reset request.", ex);
            }
        }

        public async Task<CommonResponse> ProcessPasswordOperationAsync(PasswordOperationRequest request)
        {
            if (request == null || string.IsNullOrEmpty(request.EncodedString) || string.IsNullOrEmpty(request.NewPassword))
            {
                _logger.LogWarning("Invalid {Operation} request data.", request?.GetOperationName() ?? "password operation");
                return new CommonResponse
                {
                    Message = "Invalid request data.",
                    Success = false
                };
            }

            bool isVerified = await _urlTokenService.VerifyTokenAsync(request.EncodedString);
            if (!isVerified)
            {
                _logger.LogWarning("Token verification failed for {Operation}.", request.GetOperationName());
                return new CommonResponse
                {
                    Message = $"Invalid or expired {request.GetOperationName()} token.",
                    Success = false
                };
            }

            try
            {
                if (request.NewPassword != request.ConfirmPassword)
                {
                    return new CommonResponse
                    {
                        Message = "Passwords do not match.",
                        Success = false
                    };
                }

                var decodedStringData = _urlTokenService.DecodeTokenWithUserName(request.EncodedString);
                if (string.IsNullOrEmpty(decodedStringData.Token) || string.IsNullOrEmpty(decodedStringData.UserName))
                {
                    _logger.LogWarning("Invalid token format in {Operation} request", request.GetOperationName());
                    return new CommonResponse
                    {
                        Message = "Invalid token format.",
                        Success = false
                    };
                }

                var user = await _userRepository.FindByNameAsync(decodedStringData.UserName);
                if (user == null)
                {
                    _logger.LogWarning("User not found during {Operation}: {Username}",
                        request.GetOperationName(), decodedStringData.UserName);
                    return new CommonResponse
                    {
                        Message = "User not found.",
                        Success = false
                    };
                }

                // For password resets (not initial setup), check if new password matches old one
                if (request is PasswordSetupReques)
                {
                    bool isPasswordValid = await _userRepository.CheckPasswordAsync(user, request.NewPassword);
                    if (isPasswordValid)
                    {
                        return new CommonResponse
                        {
                            Message = "New password cannot be the same as the old password.",
                            Success = false
                        };
                    }
                }

                // Store important user data
                string userEmail = user.Email;

                var isTokenValid = await _userRepository.VerifyPasswordResetTokenAsync(user, decodedStringData.Token);
                if (!isTokenValid)
                {
                    _logger.LogWarning("Invalid or expired token for user {Username}", user.UserName);
                    return new CommonResponse
                    {
                        Message = "Invalid or expired token.",
                        Success = false
                    };
                }

                var result = await _userRepository.ResetPasswordAsync(user, decodedStringData.Token, request.NewPassword);

                if (!result.Succeeded)
                {
                    _logger.LogWarning("{Operation} failed for user {Username}: {Errors}",
                        request.GetOperationName(), user.UserName,
                        string.Join(", ", result.Errors.Select(e => e.Description)));

                    return new CommonResponse
                    {
                        Message = $"{request.GetOperationName()} failed: " +
                            string.Join(", ", result.Errors.Select(e => e.Description)),
                        Success = false
                    };
                }

                // Ensure user data is preserved
                user = await _userRepository.FindByNameAsync(decodedStringData.UserName);

                if (string.IsNullOrEmpty(user.Email) && !string.IsNullOrEmpty(userEmail))
                {
                    user.Email = userEmail;
                }

                // For initial password setup, activate the account
                if (request is PasswordSetupRequest)
                {
                    user.IsActive = true;
                    _logger.LogInformation("Activating new user {Username} after initial password setup", user.UserName);
                }

                user.EmailConfirmed = true;

                var updateResult = await _userRepository.UpdateUserAsync(user);
                if (!updateResult.Succeeded)
                {
                    _logger.LogWarning("Failed to update user after {Operation}: {Username}, Errors: {Errors}",
                        request.GetOperationName(), user.UserName,
                        string.Join(", ", updateResult.Errors.Select(e => e.Description)));

                    return new CommonResponse
                    {
                        Message = $"{request.GetOperationName()} completed successfully but user data update failed.",
                        Success = true
                    };
                }

                return new CommonResponse
                {
                    Message = $"{request.GetOperationName()} completed successfully.",
                    Success = true
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred during {Operation}", request.GetOperationName());
                throw new InvalidOperationException($"An error occurred during {request.GetOperationName()}.", ex);
            }
        }

        public async Task<CommonResponse> ChangePasswordAsync(PasswordChangeRequest request, string userId)
        {
            try
            {
                var user = await _userRepository.FindByIdAsync(userId);
                if (user == null)
                {
                    _logger.LogWarning("User not found: {UserId}", userId);
                    return new CommonResponse
                    {
                        Success = false,
                        Message = "User not found"
                    };
                }

                bool isPasswordCorrect = await _userRepository.CheckPasswordAsync(user, request.OldPassword);

                if (!isPasswordCorrect)
                {
                    _logger.LogWarning("Old password is incorrect for user: {UserId}", userId);
                    return new CommonResponse
                    {
                        Success = false,
                        Message = "Old password is incorrect"
                    };
                }

                if (request.NewPassword != request.ConfirmPassword)
                {
                    _logger.LogWarning("New password and confirmation do not match for user: {UserId}", userId);
                    return new CommonResponse
                    {
                        Success = false,
                        Message = "New password and confirmation do not match"
                    };
                }

                string userEmail = user.Email;

                var token = await _userRepository.GeneratePasswordResetTokenAsync(user);

                var result = await _userRepository.ResetPasswordAsync(user, token, request.NewPassword);

                if (string.IsNullOrEmpty(user.Email) && !string.IsNullOrEmpty(userEmail))
                {
                    user.Email = userEmail;
                }
                user.EmailConfirmed = true;

                var updateResult = await _userRepository.UpdateUserAsync(user);
                if (!updateResult.Succeeded)
                {
                    _logger.LogError("Failed to update user information for user: {UserId}. Errors: {Errors}", userId, string.Join(", ", updateResult.Errors.Select(e => e.Description)));
                    return new CommonResponse
                    {
                        Success = false,
                        Message = "Failed to update user information: " + string.Join(", ", updateResult.Errors.Select(e => e.Description))
                    };
                }

                return new CommonResponse
                {
                    Success = result.Succeeded,
                    Message = result.Succeeded ? "Password changed successfully" : "Failed to change password: " + string.Join(", ", result.Errors.Select(e => e.Description))
                };
            }
            catch
            {
                _logger.LogError("An error occurred while changing the password for user: {UserId}", userId);
                throw new InvalidOperationException("An error occurred while processing the password reset request.");
            }
        }
    }
}
