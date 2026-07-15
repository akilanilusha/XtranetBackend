using IdentityModel;
using IdentityServer4;
using IdentityServer4.Extensions;
using IdentityServer4.Models;
using IdentityServer4.Services;
using IdentityServer4.Stores;
using IdentityService.Controllers.Dto.Token;
using IdentityService.Models;
using IdentityService.Models.Entities;
using IdentityService.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;

namespace IdentityService.Services
{
    public class AuthenticationTokenService : IAuthenticationTokenService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<AuthenticationTokenService> _logger;
        private readonly IClientStore _clientStore;
        private readonly IResourceStore _resourceStore;
        private readonly ITokenService _tokenService;
        private readonly IPersistedGrantStore _persistedGrantStore;
        private readonly IUserService _userService;

        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly UserManager<ApplicationUser> _userManager;

        public AuthenticationTokenService(
            IConfiguration configuration,
            ILogger<AuthenticationTokenService> logger,
            ITokenService tokenService,
            IClientStore clientStore,
            IResourceStore resourceStore,
            IPersistedGrantStore persistedGrantStore,
            IUserService userService,
            UserManager<ApplicationUser> userManager,
            RoleManager<ApplicationRole> roleManager)

        {
            _configuration = configuration;
            _logger = logger;
            _tokenService = tokenService;
            _clientStore = clientStore;
            _resourceStore = resourceStore;
            _persistedGrantStore = persistedGrantStore;
            _userService = userService;
            _userManager = userManager;
            _roleManager = roleManager;
        }

        public async Task<AuthTokenResponse> GenerateAccessTokenWithRefreshTokenAsync(ClaimsPrincipal user, string clientId)
        {
            try
            {
                _logger.LogDebug("Generating access token with refresh token for client: {ClientId}", clientId);

                var client = await _clientStore.FindClientByIdAsync(clientId);
                if (client == null)
                {
                    _logger.LogError("Client not found: {ClientId}", clientId);
                    return new AuthTokenResponse { IsError = true, Error = "Client not found" };
                }

                if (!client.AllowOfflineAccess)
                {
                    _logger.LogError("Client does not allow offline access: {ClientId}", clientId);
                    return new AuthTokenResponse { IsError = true, Error = "Client does not support refresh tokens" };
                }

                var resources = await _resourceStore.FindEnabledResourcesByScopeAsync(client.AllowedScopes);
                if (resources == null)
                {
                    _logger.LogError("Resources not found for client: {ClientId}", clientId);
                    return new AuthTokenResponse { IsError = true, Error = "Resources not found" };
                }

                var identityOptions = _configuration.GetSection("Identity").Get<IdentityOptions>();
                var issuer = identityOptions.IssuerUri;
                var now = DateTimeOffset.UtcNow;
                var jti = GenerateJti();
                var sid = GenerateSessionId();

                // Get authentication time
                var authTimeClaim = user.FindFirst(JwtClaimTypes.AuthenticationTime) ??
                                   user.FindFirst("auth_time");
                var authTime = (authTimeClaim as Claim)?.Value ?? now.ToUnixTimeSeconds().ToString();

                // Create access token
                var accessTokenData = new Token(OidcConstants.TokenTypes.AccessToken)
                {
                    CreationTime = now.DateTime,
                    Issuer = issuer,
                    Lifetime = client.AccessTokenLifetime,
                    ClientId = client.ClientId,
                    AccessTokenType = client.AccessTokenType,
                    Audiences = new List<string> { "xtranet" },
                    Claims = new List<Claim>
                    {
                        new(JwtClaimTypes.ClientId, client.ClientId),
                        new(JwtClaimTypes.Subject, user.GetSubjectId()),
                        new(JwtClaimTypes.AuthenticationTime, authTime, ClaimValueTypes.Integer64),
                        new(JwtClaimTypes.IdentityProvider, IdentityServerConstants.LocalIdentityProvider),
                        new(JwtClaimTypes.JwtId, jti),
                        new(JwtClaimTypes.SessionId, sid),
                        new(JwtClaimTypes.IssuedAt, now.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
                        new(JwtClaimTypes.Scope, IdentityServerConstants.StandardScopes.OpenId),
                        new(JwtClaimTypes.Scope, IdentityServerConstants.StandardScopes.Profile),
                        new(JwtClaimTypes.Scope, XtranetScopes.XtranetId),
                        new(JwtClaimTypes.Scope, XtranetScopes.Xtranet),
                        new(JwtClaimTypes.AuthenticationMethod, "pwd"),
                    }
                };

                // Add user claims
                foreach (var claim in user.Claims)
                {
                    if (claim.Type == AppClaims.CommerceRole || claim.Type == AppClaims.ValidTenants)
                    {
                        accessTokenData.Claims.Add(claim);
                    }
                }

                var accessTokenString = await _tokenService.CreateSecurityTokenAsync(accessTokenData);

                // Create refresh token with serializable data
                var refreshTokenKey = GenerateJti();
                var refreshTokenData = new RefreshTokenData
                {
                    CreationTime = now.DateTime,
                    Lifetime = client.AbsoluteRefreshTokenLifetime,
                    ClientId = client.ClientId,
                    SubjectId = user.GetSubjectId(),
                    SessionId = sid,
                    TokenData = new SerializableTokenData
                    {
                        Issuer = accessTokenData.Issuer,
                        Audiences = accessTokenData.Audiences?.ToList() ?? new List<string>(),
                        Claims = accessTokenData.Claims?.Select(c => new SerializableClaim(c)).ToList() ?? new List<SerializableClaim>(),
                        AccessTokenType = (int)accessTokenData.AccessTokenType
                    }
                };

                // Store refresh token in persisted grant store
                await _persistedGrantStore.StoreAsync(new PersistedGrant
                {
                    Key = refreshTokenKey,
                    Type = IdentityServerConstants.PersistedGrantTypes.RefreshToken,
                    SubjectId = user.GetSubjectId(),
                    SessionId = sid,
                    ClientId = client.ClientId,
                    Description = null,
                    CreationTime = now.DateTime,
                    Expiration = now.DateTime.AddSeconds(client.AbsoluteRefreshTokenLifetime),
                    ConsumedTime = null,
                    Data = JsonSerializer.Serialize(refreshTokenData)
                });

                _logger.LogDebug("Successfully generated access token and refresh token for user: {SubjectId}", user.GetSubjectId());

                return new AuthTokenResponse
                {
                    AccessToken = accessTokenString,
                    RefreshTokenKey = refreshTokenKey,
                    ExpiresIn = client.AccessTokenLifetime,
                    TokenType = "Bearer",
                    IsError = false
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating access token with refresh token for client: {ClientId}", clientId);
                return new AuthTokenResponse { IsError = true, Error = "Internal server error" };
            }
        }



        public async Task<AuthTokenResponse> RefreshAccessTokenAsync(string refreshTokenKey, string clientId)
        {
            try
            {
                _logger.LogDebug("Refreshing access token for client: {ClientId}", clientId);

                if (string.IsNullOrEmpty(refreshTokenKey))
                    return new AuthTokenResponse { IsError = true, Error = "Invalid refresh token" };

                var client = await _clientStore.FindClientByIdAsync(clientId);
                if (client == null)
                    return new AuthTokenResponse { IsError = true, Error = "Client not found" };

                var grant = await _persistedGrantStore.GetAsync(refreshTokenKey);
                if (grant == null || grant.Type != IdentityServerConstants.PersistedGrantTypes.RefreshToken)
                    return new AuthTokenResponse { IsError = true, Error = "Invalid refresh token" };

                if (grant.Expiration.HasValue && grant.Expiration.Value < DateTime.UtcNow)
                {
                    await _persistedGrantStore.RemoveAsync(refreshTokenKey);
                    return new AuthTokenResponse { IsError = true, Error = "Refresh token expired" };
                }

                var refreshTokenData = JsonSerializer.Deserialize<RefreshTokenData>(grant.Data);
                if (!await _userService.IsUserActiveAsync(refreshTokenData.SubjectId))
                {
                    await _persistedGrantStore.RemoveAsync(refreshTokenKey);
                    return new AuthTokenResponse { IsError = true, Error = "User account is deactivated" };
                }

                var now = DateTimeOffset.UtcNow;
                var jti = GenerateJti(); // Ensure GenerateJti() is available in your class

                var newAccessTokenData = new Token(OidcConstants.TokenTypes.AccessToken)
                {
                    CreationTime = now.DateTime,
                    Issuer = refreshTokenData.TokenData.Issuer,
                    Lifetime = client.AccessTokenLifetime,
                    ClientId = client.ClientId,
                    AccessTokenType = (AccessTokenType)refreshTokenData.TokenData.AccessTokenType,
                    Audiences = refreshTokenData.TokenData.Audiences,
                    Claims = new List<Claim>()
                };

                // --- THE FIX: SANITIZATION LOOP ---
                foreach (var serializableClaim in refreshTokenData.TokenData.Claims)
                {
                    // 1. Keep Protocol Claims (sub, iss, etc.)
                    if (IsProtocolClaim(serializableClaim.Type))
                    {
                        if (serializableClaim.Type == JwtClaimTypes.JwtId)
                            newAccessTokenData.Claims.Add(new Claim(JwtClaimTypes.JwtId, jti));
                        else if (serializableClaim.Type == JwtClaimTypes.IssuedAt)
                            newAccessTokenData.Claims.Add(new Claim(JwtClaimTypes.IssuedAt, now.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64));
                        else
                            newAccessTokenData.Claims.Add(serializableClaim.ToClaim());
                    }
                    // 2. Keep ONLY Role and Tenant. DROP everything else (like 'permission').
                    else if (serializableClaim.Type == AppClaims.CommerceRole ||
                             serializableClaim.Type == AppClaims.ValidTenants)
                    {
                        newAccessTokenData.Claims.Add(serializableClaim.ToClaim());
                    }
                }
                // ----------------------------------

                var newAccessTokenString = await _tokenService.CreateSecurityTokenAsync(newAccessTokenData);

                // Handle Refresh Token Rotation
                string newRefreshTokenKey = refreshTokenKey;
                if (client.RefreshTokenUsage == TokenUsage.OneTimeOnly)
                {
                    await _persistedGrantStore.RemoveAsync(refreshTokenKey);
                    newRefreshTokenKey = GenerateJti();

                    // Store the CLEAN claims for the next time
                    refreshTokenData.TokenData.Claims = newAccessTokenData.Claims.Select(c => new SerializableClaim(c)).ToList();

                    await _persistedGrantStore.StoreAsync(new PersistedGrant
                    {
                        Key = newRefreshTokenKey,
                        Type = IdentityServerConstants.PersistedGrantTypes.RefreshToken,
                        SubjectId = grant.SubjectId,
                        SessionId = grant.SessionId,
                        ClientId = client.ClientId,
                        CreationTime = now.DateTime,
                        Expiration = now.DateTime.AddSeconds(client.AbsoluteRefreshTokenLifetime),
                        Data = JsonSerializer.Serialize(refreshTokenData)
                    });
                }

                return new AuthTokenResponse
                {
                    AccessToken = newAccessTokenString,
                    RefreshTokenKey = newRefreshTokenKey,
                    ExpiresIn = client.AccessTokenLifetime,
                    TokenType = "Bearer",
                    IsError = false
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error refreshing token");
                return new AuthTokenResponse { IsError = true, Error = "Internal server error" };
            }
        }

        public async Task RevokeRefreshTokenAsync(string refreshTokenKey, string clientId)
        {
            try
            {
                _logger.LogDebug("Revoking refresh token for client: {ClientId}", clientId);

                if (string.IsNullOrEmpty(refreshTokenKey))
                {
                    _logger.LogWarning("Refresh token is null or empty");
                    return;
                }

                var grant = await _persistedGrantStore.GetAsync(refreshTokenKey);
                if (grant == null)
                {
                    _logger.LogDebug("Refresh token not found, may have been already revoked: {RefreshToken}", refreshTokenKey);
                    return;
                }

                if (grant.Type != IdentityServerConstants.PersistedGrantTypes.RefreshToken)
                {
                    _logger.LogWarning("Grant is not a refresh token: {RefreshToken}", refreshTokenKey);
                    return;
                }

                if (grant.ClientId != clientId)
                {
                    _logger.LogWarning("Refresh token client mismatch during revocation. Expected: {ExpectedClientId}, Actual: {ActualClientId}", clientId, grant.ClientId);
                    return;
                }

                await _persistedGrantStore.RemoveAsync(refreshTokenKey);
                _logger.LogDebug("Successfully revoked refresh token for user: {SubjectId}", grant.SubjectId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error revoking refresh token for client: {ClientId}", clientId);
            }
        }

        public async Task<HashSet<string>> GetUserPermissionsAsync(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return new HashSet<string>();

            var permissions = new HashSet<string>();

            // Get all roles assigned to the user
            var userRoles = await _userManager.GetRolesAsync(user);

            foreach (var roleName in userRoles)
            {
                var role = await _roleManager.FindByNameAsync(roleName);
                if (role != null)
                {
                    // Get all claims (permissions) assigned to this role
                    var roleClaims = await _roleManager.GetClaimsAsync(role);

                    foreach (var claim in roleClaims)
                    {
                        if (claim.Type == "permission")
                        {
                            permissions.Add(claim.Value);
                        }
                    }
                }
            }

            return permissions;
        }


        private static string GenerateJti()
        {
            return Guid.NewGuid().ToString("N").ToUpperInvariant();
        }

        private static string GenerateSessionId()
        {
            return Guid.NewGuid().ToString("N").ToUpperInvariant();
        }

        private bool IsProtocolClaim(string claimType)
        {
            return new HashSet<string> {
        JwtClaimTypes.Subject, JwtClaimTypes.AuthenticationTime, JwtClaimTypes.IdentityProvider,
        JwtClaimTypes.JwtId, JwtClaimTypes.SessionId, JwtClaimTypes.IssuedAt, JwtClaimTypes.Scope,
        JwtClaimTypes.AuthenticationMethod, JwtClaimTypes.ClientId, JwtClaimTypes.Audience,
        JwtClaimTypes.Issuer, JwtClaimTypes.NotBefore, JwtClaimTypes.Expiration
    }.Contains(claimType);
        }
    }
}
