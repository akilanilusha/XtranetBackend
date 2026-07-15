using IdentityModel;
using IdentityService.Repositories.Interfaces;
using IdentityService.Services.Interfaces;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using System;
using System.Text;
using System.Threading.Tasks;

namespace IdentityService.Services
{
    public class UrlTokenService : IUrlTokenService
    {
        private readonly IUserRepository _userRepository;
        private readonly ILogger<UrlTokenService> _logger;

        public UrlTokenService(IUserRepository userRepository, ILogger<UrlTokenService> logger)
        {
            _userRepository = userRepository;
            _logger = logger;
        }

        public async Task<string> GenerateEncodedUrlStringAsync(string email, string baseUrl)
        {
            if (string.IsNullOrEmpty(email))
            {
                _logger.LogWarning("Email parameter is null or empty");
                throw new ArgumentException("Email cannot be null or empty.", nameof(email));
            }

            if (string.IsNullOrEmpty(baseUrl))
            {
                _logger.LogWarning("BaseUrl parameter is null or empty");
                throw new ArgumentException("Base URL cannot be null or empty.", nameof(baseUrl));
            }

            try
            {
                var user = await _userRepository.FindByEmailAsync(email);
                if (user == null)
                {
                    _logger.LogWarning("User not found for email: {email}", email);
                    throw new InvalidOperationException($"User not found for the provided email.");
                }

                var token = await _userRepository.GeneratePasswordResetTokenAsync(user);
                if (string.IsNullOrEmpty(token))
                {
                    _logger.LogError("Failed to generate password reset token for user: {email}", email);
                    throw new InvalidOperationException("Failed to generate password reset token.");
                }

                var encodedToken = EncodeTokenWithUserName(token, user.UserName);
                return $"{baseUrl}/{encodedToken}";
            }
            catch (Exception ex) when (ex is not ArgumentException && ex is not InvalidOperationException)
            {
                _logger.LogError(ex, "An error occurred while generating encoded URL string for email: {email}", email);
                throw new InvalidOperationException("An error occurred while generating the password reset link.", ex);
            }
        }

        public async Task<bool> VerifyTokenAsync(string encodedString)
        {
            if (string.IsNullOrEmpty(encodedString))
            {
                _logger.LogWarning("Token verification failed: Encoded string is empty");
                return false;
            }

            try
            {
                var decodedStringData = DecodeTokenWithUserName(encodedString);

                if (string.IsNullOrEmpty(decodedStringData.Token) || string.IsNullOrEmpty(decodedStringData.UserName))
                {
                    _logger.LogWarning("Invalid token format in verification request");
                    return false;
                }

                var user = await _userRepository.FindByNameAsync(decodedStringData.UserName);
                if (user == null)
                {
                    _logger.LogWarning("User not found during token verification: {Username}", decodedStringData.UserName);
                    return false;
                }

                return await _userRepository.VerifyPasswordResetTokenAsync(user, decodedStringData.Token);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while verifying the token");
                throw new InvalidOperationException("An error occurred while verifying the token", ex);
            }
        }

        public (string UserName, string Token) DecodeTokenWithUserName(string encodedString)
        {
            try
            {
                var bytes = WebEncoders.Base64UrlDecode(encodedString);
                var decodedString = Encoding.UTF8.GetString(bytes);

                var queryParams = QueryHelpers.ParseQuery("?" + decodedString);

                if (!queryParams.ContainsKey("user") || !queryParams.ContainsKey("token"))
                {
                    return (UserName: string.Empty, Token: string.Empty);
                }

                var userName = queryParams["user"].ToString();
                var token = Uri.UnescapeDataString(queryParams["token"].ToString());

                return (UserName: userName, Token: token);
            }
            catch
            {
                return (UserName: string.Empty, Token: string.Empty);
            }
        }

        private string EncodeTokenWithUserName(string token, string userName)
        {
            var urlEncodedToken = Uri.EscapeDataString(token);
            var tokenWithUserName = $"user={userName}&token={urlEncodedToken}";
            var bytes = Encoding.UTF8.GetBytes(tokenWithUserName);
            return WebEncoders.Base64UrlEncode(bytes);
        }
    }
}