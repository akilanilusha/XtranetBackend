using IdentityModel;
using IdentityModel.Client;
using IdentityServer4;
using IdentityServer4.Events;
using IdentityServer4.Services;
using IdentityService.Controllers.Dto.Error;
using IdentityService.Controllers.Dto.Login;
using IdentityService.Models;
using IdentityService.Models.Entities;
using IdentityService.Services.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace IdentityService.Controllers
{
    [ApiController]
    [Route("v0/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IAuthenticationTokenService _tokenService;
        private readonly IEventService _events;
        private readonly ILogger<AuthController> _logger;
        private readonly RoleManager<ApplicationRole> _roleManager;
        private static readonly string CookieName = "_Host-rotate_token";
        private static readonly string ClientId = "commerce-management-app";

        public AuthController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IAuthenticationTokenService tokenService,
            IEventService events,
            ILogger<AuthController> logger,
            RoleManager<ApplicationRole> roleManager)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _tokenService = tokenService;
            _events = events;
            _logger = logger;
            _roleManager = roleManager;
        }

        // ========================================================================
        // 1. LOGIN (Unchanged)
        // ========================================================================
        [HttpPost("login")]
        [Consumes("application/json")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            try
            {
                if (request == null || !ModelState.IsValid)
                {
                    return BadRequest(new { error = "invalid_request", error_description = "Invalid request data" });
                }

                var user = await _userManager.FindByNameAsync(request.Username);
                if (user == null)
                {
                    await _events.RaiseAsync(new UserLoginFailureEvent(request.Username, "invalid credentials"));
                    return BadRequest(new ErrorResponse { StatusCode = 400, Message = "Invalid username or password" });
                }

                if (!user.IsActive)
                {
                    _logger.LogWarning("Login attempt for deactivated account '{Username}'", request.Username);
                    await _events.RaiseAsync(new UserLoginFailureEvent(request.Username, "account deactivated"));
                    return BadRequest(new ErrorResponse { StatusCode = 403, Message = "This account has been deactivated. Please contact admin." });
                }

                if (await _userManager.IsLockedOutAsync(user))
                {
                    _logger.LogWarning("Login attempt for locked account '{Username}'", request.Username);
                    await _events.RaiseAsync(new UserLoginFailureEvent(request.Username, "account locked"));
                    return BadRequest(new ErrorResponse { StatusCode = 429, Message = "Account is locked due to multiple failed login attempts. Please try again later." });
                }

                var result = await _signInManager.PasswordSignInAsync(user, request.Password, request.RememberLogin, lockoutOnFailure: true);

                if (!result.Succeeded)
                {
                    var errorMessage = "Invalid username or password";
                    var errorCode = "invalid_credentials";

                    if (result.IsLockedOut)
                    {
                        errorMessage = "Account locked due to multiple failed attempts";
                        errorCode = "account_locked";
                    }

                    await _events.RaiseAsync(new UserLoginFailureEvent(request.Username, errorCode));
                    return BadRequest(new ErrorResponse { StatusCode = 400, Message = errorMessage });
                }

                _logger.LogInformation("Successful login for user '{Username}'", request.Username);

                // Keep the identity token minimal: sub (from IdentityServerUser's
                // constructor), name (DisplayName below), and system_role. No
                // role/permission claims baked in at login — those depend on which
                // tenant the user is acting in, resolved later via the tenant-scoped
                // permissions endpoint (GET /v0/permissions/me/tenant/{tenantId}).
                var identityServerUser = new IdentityServerUser(user.Id)
                {
                    DisplayName = user.UserName,
                    AuthenticationTime = DateTime.UtcNow,
                    IdentityProvider = IdentityServerConstants.LocalIdentityProvider,
                    AdditionalClaims = new List<Claim>
                    {
                        new Claim(AppClaims.SystemRole, user.SystemRole.ToString())
                    }
                };

                var authProperties = new AuthenticationProperties
                {
                    IsPersistent = request.RememberLogin,
                    ExpiresUtc = request.RememberLogin ? DateTimeOffset.UtcNow.AddDays(30) : DateTimeOffset.UtcNow.AddHours(8),
                    AllowRefresh = true
                };

                await HttpContext.SignInAsync(IdentityServerConstants.DefaultCookieAuthenticationScheme, identityServerUser.CreatePrincipal(), authProperties);
                await _events.RaiseAsync(new UserLoginSuccessEvent(user.UserName, user.Id, user.UserName));

                return Ok(new LoginResponseDto { UserId = user.Id, Success = true, Message = "Login successful" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Login error for user '{Username}'", request?.Username);
                return StatusCode(500, new { error = "server_error", error_description = "An internal error occurred." });
            }
        }

        // ========================================================================
        // 2. TOKEN EXCHANGE (Unchanged)
        // ========================================================================
        [HttpPost("token")]
        [Authorize(AuthenticationSchemes = IdentityServerConstants.DefaultCookieAuthenticationScheme)]
        public async Task<IActionResult> ExchangeToken()
        {
            try
            {
                var authResult = await HttpContext.AuthenticateAsync(IdentityServerConstants.DefaultCookieAuthenticationScheme);
                if (!authResult.Succeeded) return BadRequest(new { error = "User not authenticated" });

                var tokenResponse = await _tokenService.GenerateAccessTokenWithRefreshTokenAsync(authResult.Principal, ClientId);
                if (tokenResponse.IsError) return BadRequest(new { error = tokenResponse.Error });

                var cookieExpiry = authResult.Properties.IsPersistent ? DateTimeOffset.UtcNow.AddDays(7) : DateTimeOffset.UtcNow.AddHours(8);

                Response.Cookies.Append(CookieName, tokenResponse.RefreshTokenKey, new CookieOptions
                {
                    HttpOnly = true,
                    Secure = Request.IsHttps,
                    SameSite = SameSiteMode.Lax,
                    Expires = cookieExpiry
                });

                return Ok(new
                {
                    access_token = tokenResponse.AccessToken,
                    expires_in = tokenResponse.ExpiresIn,
                    token_type = tokenResponse.TokenType
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Token exchange error");
                return StatusCode(500, new { error = "Token exchange failed" });
            }
        }

        // ========================================================================
        // 3. REFRESH TOKEN (Unchanged)
        // ========================================================================
        [HttpPost("refresh")]
        [Authorize(AuthenticationSchemes = IdentityServerConstants.DefaultCookieAuthenticationScheme)]
        public async Task<IActionResult> RefreshToken()
        {
            try
            {
                var authResult = await HttpContext.AuthenticateAsync(IdentityServerConstants.DefaultCookieAuthenticationScheme);
                if (!authResult.Succeeded) return Unauthorized(new { error = "Session expired" });

                var refreshTokenKey = Request.Cookies[CookieName];
                if (string.IsNullOrEmpty(refreshTokenKey)) return Unauthorized(new { error = "Refresh token not found" });

                var tokenResponse = await _tokenService.RefreshAccessTokenAsync(refreshTokenKey, ClientId);
                if (tokenResponse == null || tokenResponse.IsError) return Unauthorized(new { error = tokenResponse?.Error ?? "Invalid refresh token" });

                var cookieExpiry = authResult.Properties.IsPersistent ? DateTimeOffset.UtcNow.AddDays(7) : DateTimeOffset.UtcNow.AddHours(8);

                Response.Cookies.Append(CookieName, tokenResponse.RefreshTokenKey, new CookieOptions
                {
                    HttpOnly = true,
                    Secure = Request.IsHttps,
                    SameSite = SameSiteMode.Lax,
                    Expires = cookieExpiry
                });

                return Ok(new
                {
                    access_token = tokenResponse.AccessToken,
                    expires_in = tokenResponse.ExpiresIn,
                    token_type = tokenResponse.TokenType,
                    session_type = authResult.Properties.IsPersistent ? "persistent" : "session"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Token refresh error");
                return StatusCode(500, new { error = "Token refresh failed" });
            }
        }

        // ========================================================================
        // 4. LOGOUT (Fixed)
        // Supports Bearer Token Logout for React
        // ========================================================================
        [HttpPost("logout")]
        [Authorize(AuthenticationSchemes = "Bearer,Identity.Application")]
        public async Task<IActionResult> LogoutAsync()
        {
            try
            {
                var userId = User.FindFirst("sub")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var userName = User.Identity?.Name ?? "Unknown";

                // Even if userId is missing, we proceed to clear cookies to ensure logout
                await _signInManager.SignOutAsync();
                await HttpContext.SignOutAsync(IdentityServerConstants.DefaultCookieAuthenticationScheme);

                if (!string.IsNullOrEmpty(userId))
                {
                    await _events.RaiseAsync(new UserLogoutSuccessEvent(userId, userName));
                    _logger.LogInformation("User {UserId} logged out successfully", userId);
                }

                var refreshTokenKey = Request.Cookies[CookieName];
                if (!string.IsNullOrEmpty(refreshTokenKey))
                {
                    await _tokenService.RevokeRefreshTokenAsync(refreshTokenKey, ClientId);
                    Response.Cookies.Delete(CookieName);
                }

                return Ok(new { message = "Logged out successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Logout error");
                return StatusCode(500, new { error = "Internal server error during logout" });
            }
        }

        // ========================================================================
        // 5. USER INFO (Fixed)
        // Removed manual Cookie check. Now accepts Bearer Tokens.
        // ========================================================================
        [HttpGet("userinfo")]
        [Authorize(AuthenticationSchemes = "Bearer,Identity.Application")]
        [ProducesResponseType(typeof(UserInfoResponse), 200)]
        [ProducesResponseType(401)]
        [ProducesResponseType(500)]
        public async Task<IActionResult> GetUserInfo()
        {
            try
            {
                var userId = User.FindFirst("sub")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId)) return Unauthorized(new { error = "User not authenticated" });

                var user = await _userManager.FindByIdAsync(userId);
                if (user == null) return NotFound(new { error = "User not found" });

                // 1. Get Claims (This likely includes "tenant_id" if it was saved during login)
                var userClaims = await _userManager.GetClaimsAsync(user);

                // 2. Convert to Dictionary
                var userInfo = userClaims.ToDictionary(claim => claim.Type, claim => claim.Value);

                // 3. Add Standard Claims
                userInfo[JwtClaimTypes.Subject] = userId;
                userInfo[JwtClaimTypes.PreferredUserName] = user.UserName;

                // 4. FIX: Fetch Roles explicitly since 'user.Role' does not exist
                if (!userInfo.ContainsKey("role"))
                {
                    var roles = await _userManager.GetRolesAsync(user);
                    userInfo["role"] = roles.FirstOrDefault() ?? ""; // Take the first role or empty
                }

                // 5. FIX: Ensure Tenant ID is present
                // If it wasn't in the claims, check if we can find it in the User Claims list manually
                if (!userInfo.ContainsKey("tenant_id"))
                {
                    // Attempt to find it in the list we just fetched
                    var tenantClaim = userClaims.FirstOrDefault(c => c.Type == "tenant_id");
                    if (tenantClaim != null)
                    {
                        userInfo["tenant_id"] = tenantClaim.Value;
                    }
                }

                return Ok(userInfo);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving user info");
                return StatusCode(500, new { error = "Internal server error" });
            }
        }

        // ========================================================================
        // 6. PERMISSIONS (Fixed)
        // Updated to use safer Claim retrieval
        // ========================================================================
        [HttpGet("me/permissions")]
        [Authorize(AuthenticationSchemes = "Bearer,Identity.Application")]
        public async Task<IActionResult> GetMyPermissions()
        {
            try
            {
                var userId = User.FindFirst("sub")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId)) return Unauthorized(new { error = "Invalid token: Missing subject" });

                var user = await _userManager.FindByIdAsync(userId);
                if (user == null) return NotFound(new { error = "User not found" });

                var permissions = new HashSet<string>();
                var userRoles = await _userManager.GetRolesAsync(user);

                foreach (var roleName in userRoles)
                {
                    var role = await _roleManager.FindByNameAsync(roleName);
                    if (role != null)
                    {
                        var roleClaims = await _roleManager.GetClaimsAsync(role);
                        foreach (var claim in roleClaims.Where(c => c.Type == AppClaims.Permission))
                        {
                            permissions.Add(claim.Value);
                        }
                    }
                }
                return Ok(permissions);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving user permissions");
                return StatusCode(500, new { error = "Internal server error" });
            }
        }
    }
}