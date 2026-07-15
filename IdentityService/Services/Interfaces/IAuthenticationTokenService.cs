using IdentityService.Controllers.Dto.Token;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;

namespace IdentityService.Services.Interfaces
{
    public interface IAuthenticationTokenService
    {
        Task<AuthTokenResponse> GenerateAccessTokenWithRefreshTokenAsync(ClaimsPrincipal user, string clientId);
        Task<AuthTokenResponse> RefreshAccessTokenAsync(string refreshToken, string clientId);
        Task RevokeRefreshTokenAsync(string refreshToken, string clientId);
        Task<HashSet<string>> GetUserPermissionsAsync(string userId);
    }
}
