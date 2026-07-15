using Identity2.Controllers.Dto.Email;
using Identity2.Controllers.Dto.UserManage;
using Identity2.Models;
using Identity2.Models.Entities;
using Identity2.Repositories.Interfaces;
using Identity2.Services.Interfaces;
using IdentityModel;
using IdentityServer4.Stores;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Identity2.Services
{
    /// <summary>
    /// Service layer for user management - contains business logic and throws descriptive exceptions
    /// No logging is done at this layer - all logging is handled by the controller
    /// </summary>
    public class UserService : IUserService
    {
        private readonly IUserRepository _userRepository;
        private readonly IEmailService _emailService;
        private readonly IPersistedGrantStore _persistedGrantStore;
        private readonly IUrlTokenService _urlTokenService;
        private readonly IMemoryCache _cache;
        private readonly IRoleManagementService _roleManagementService;
        private readonly TimeSpan _cacheDuration = TimeSpan.FromMinutes(5);
        private readonly IPermissionService _permissionService;
        private readonly HttpClient _httpClient;
        private readonly Microsoft.Extensions.Options.IOptions<IdentityOptions> _options;

        public UserService(
            IUserRepository userRepository,
            IEmailService emailService,
            IPersistedGrantStore persistedGrantStore,
            IMemoryCache cache,
            IUrlTokenService urlTokenService,
            IRoleManagementService roleManagementService,
            IPermissionService permissionService,
            HttpClient httpClient,
            Microsoft.Extensions.Options.IOptions<IdentityOptions> options)
        {
            _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
            _emailService = emailService ?? throw new ArgumentNullException(nameof(emailService));
            _persistedGrantStore = persistedGrantStore ?? throw new ArgumentNullException(nameof(persistedGrantStore));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _urlTokenService = urlTokenService ?? throw new ArgumentNullException(nameof(urlTokenService));
            _roleManagementService = roleManagementService ?? throw new ArgumentNullException(nameof(roleManagementService));
            _permissionService = permissionService ?? throw new ArgumentNullException(nameof(permissionService));
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        public async Task<UserCreateResponse> CreateAsync(UserCreateRequest request, string currentUserRole, string currentUserTenants)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request), "User creation request cannot be null");

            var existingUserEmail = await _userRepository.FindByEmailAsync(request.Email);
            var existingUserName = await _userRepository.FindByNameAsync(request.UserName);

            if (existingUserName != null || existingUserEmail != null)
            {
                throw new InvalidOperationException($"User with email '{request.Email}' or username '{request.UserName}' already exists");
            }

            var newUser = new ApplicationUser
            {
                Id = Guid.NewGuid().ToString(),
                UserName = request.UserName,
                NormalizedUserName = request.UserName.ToUpperInvariant(),
                Email = request.Email,
                NormalizedEmail = request.Email.ToUpperInvariant(),
                PhoneNumber = request.Phone
            };

            var strategy = _userRepository.DbContext.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _userRepository.BeginTransactionAsync();
                try
                {
                    var createResult = await _userRepository.CreateUserAsync(newUser);
                    if (!createResult.Succeeded)
                    {
                        var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
                        throw new InvalidOperationException($"Failed to create user '{request.Email}': {errors}");
                    }

                    var roleAssignResult = await _userRepository.AddToRoleAsync(newUser, request.Role);
                    if (!roleAssignResult.Succeeded)
                    {
                        var errors = string.Join(", ", roleAssignResult.Errors.Select(e => e.Description));
                        throw new InvalidOperationException($"Failed to assign role '{request.Role}' to user '{request.Email}': {errors}");
                    }

                    var parsedTenantIds = ParseTenantIds(request.TenantId);

                    var claims = new List<Claim>
                    {
                        new Claim(JwtClaimTypes.GivenName, request.FirstName),
                        new Claim(JwtClaimTypes.FamilyName, request.LastName),
                        new Claim(JwtClaimTypes.Name, $"{request.FirstName} {request.LastName}".Trim()),
                        new Claim(CommerceClaims.CommerceRole, request.Role),
                        new Claim(CommerceClaims.ValidTenants, JsonConvert.SerializeObject(parsedTenantIds)),
                        new Claim(CommerceClaims.ValidTenantNames, request.TenantName)
                    };

                    var claimsResult = await _userRepository.AddUserClaimsAsync(newUser, claims);
                    if (!claimsResult.Succeeded)
                    {
                        var errors = string.Join(", ", claimsResult.Errors.Select(e => e.Description));
                        throw new InvalidOperationException($"Failed to add claims to user '{request.Email}': {errors}");
                    }

                    var callBackUrl = await _urlTokenService.GenerateEncodedUrlStringAsync(request.Email, request.ClientCallBackUrl);

                    var mailRequest = new MailRequest
                    {
                        Email = request.Email,
                        Template = "WelcomeSetPasswordTemplate",
                        Subject = "Welcome to Adventure Hub – Set Up Your Password",
                        Placeholders = new Dictionary<string, string>
                        {
                            { "callbackUrl", callBackUrl },
                            { "userName", request.UserName }
                        }
                    };

                    var emailResult = await _emailService.SendEmailAsync(mailRequest);
                    if (!emailResult.Success)
                    {
                        throw new InvalidOperationException($"Failed to send welcome email to user '{request.Email}'");
                    }

                    await transaction.CommitAsync();

                    return new UserCreateResponse
                    {
                        UserName = newUser.UserName,
                        UserId = newUser.Id,
                        Phone = newUser.PhoneNumber
                    };
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            });
        }

        public async Task<PaginatedUsersResponse> GetAllUsersAsync(
            int page,
            int pageSize,
            string currentUserId,
            string currentUserRole,
            string currentUserTenantsJson,
            string userId,
            string currentTenantId = null)
        {
            if (page < 1 || pageSize < 1)
                throw new ArgumentException("Page and PageSize must be greater than 0");

            List<string> allowedTenantIds = null; // Null = all tenants

            var permissions = await _permissionService.GetUserPermissionsAsync(userId);
            bool isOneTripAdmin = string.Equals(currentUserRole, "OneTripAdmin", StringComparison.OrdinalIgnoreCase);

            // Check if user has ViewAny permission (which is only returned if role has IsCrossTenant = true)
            if (permissions.Contains(Permissions.Users.ViewAny))
            {
                // User has cross-tenant view permission - see all users
                allowedTenantIds = null;
            }
            else if (permissions.Contains(Permissions.Users.View))
            {
                // User has tenant-scoped view permission - see only their tenants
                if (isOneTripAdmin && !string.IsNullOrEmpty(currentTenantId))
                {
                    allowedTenantIds = new List<string> { currentTenantId };
                }
                else
                {
                    allowedTenantIds = ParseTenantIds(currentUserTenantsJson);
                }

                if (!allowedTenantIds.Any())
                {
                    return new PaginatedUsersResponse(new List<UsersResponse>(), 0, page, pageSize);
                }
            }
            else
            {
                // User has no view permission - return empty
                return new PaginatedUsersResponse(new List<UsersResponse>(), 0, page, pageSize);
            }

            var (users, totalCount) = await _userRepository.GetUsersByTenantsPaginatedAsync(
                allowedTenantIds,
                page,
                pageSize
            );

            var usersResponse = await BuildUsersResponseAsync(users);
            return new PaginatedUsersResponse(usersResponse, totalCount, page, pageSize);
        }

        public async Task<UsersResponse> GetUserByIdAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new ArgumentException("UserId cannot be null or empty", nameof(userId));
            }

            var user = await _userRepository.FindByIdAsync(userId);

            if (user == null)
            {
                return null;
            }

            var usersResponse = await BuildUsersResponseAsync(new List<ApplicationUser> { user });
            return usersResponse.FirstOrDefault();
        }

        public async Task<UserUpdateResponse> UpdateUserByIdAsync(string userId, UserUpdateRequest request)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new ArgumentException("UserId cannot be null or empty", nameof(userId));
            }

            if (request == null)
            {
                throw new ArgumentNullException(nameof(request), "Update request cannot be null");
            }

            var existingUser = await _userRepository.FindByIdAsync(userId);
            if (existingUser == null)
            {
                throw new InvalidOperationException($"User not found with ID: {userId}");
            }

            // Check for email conflicts
            if (!string.IsNullOrEmpty(request.Email) && request.Email != existingUser.Email)
            {
                var userWithEmail = await _userRepository.FindByEmailAsync(request.Email);
                if (userWithEmail != null && userWithEmail.Id != existingUser.Id)
                {
                    throw new InvalidOperationException($"Email '{request.Email}' is already in use by another user");
                }
            }

            // Track if email is changing
            bool isEmailChanging = !string.IsNullOrEmpty(request.Email) &&
                                    request.Email != existingUser.Email;

            var strategy = _userRepository.DbContext.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _userRepository.BeginTransactionAsync();
                try
                {
                    // Update user properties
                    existingUser.Email = request.Email;
                    existingUser.NormalizedEmail = request.Email.ToUpperInvariant();
                    existingUser.PhoneNumber = request.Phone;

                    // If email is changing, mark it as unconfirmed
                    if (isEmailChanging)
                    {
                        existingUser.EmailConfirmed = false;
                    }

                    var updateResult = await _userRepository.UpdateUserAsync(existingUser);
                    if (!updateResult.Succeeded)
                    {
                        var errors = string.Join(", ", updateResult.Errors.Select(e => e.Description));
                        throw new InvalidOperationException($"Failed to update user '{userId}': {errors}");
                    }

                    // Update roles
                    var currentRole = await _userRepository.GetUserRoleAsync(existingUser);
                    if (currentRole != null)
                    {
                        var removeRolesResult = await _userRepository.RemoveFromRoleAsync(existingUser, currentRole);
                        if (!removeRolesResult.Succeeded)
                        {
                            var errors = string.Join(", ", removeRolesResult.Errors.Select(e => e.Description));
                            throw new InvalidOperationException($"Failed to remove role '{currentRole}' from user '{userId}': {errors}");
                        }
                    }

                    var addRoleResult = await _userRepository.AddToRoleAsync(existingUser, request.Role);
                    if (!addRoleResult.Succeeded)
                    {
                        var errors = string.Join(", ", addRoleResult.Errors.Select(e => e.Description));
                        throw new InvalidOperationException($"Failed to add role '{request.Role}' to user '{userId}': {errors}");
                    }

                    // Update claims
                    var currentClaims = await _userRepository.GetUserClaimsAsync(existingUser);
                    var claimsToRemove = currentClaims.Where(c =>
                        c.Type == JwtClaimTypes.GivenName ||
                        c.Type == JwtClaimTypes.FamilyName ||
                        c.Type == JwtClaimTypes.Name ||
                        c.Type == CommerceClaims.CommerceRole).ToList();

                    if (claimsToRemove.Any())
                    {
                        var removeClaimsResult = await _userRepository.RemoveUserClaimsAsync(existingUser, claimsToRemove);
                        if (!removeClaimsResult.Succeeded)
                        {
                            var errors = string.Join(", ", removeClaimsResult.Errors.Select(e => e.Description));
                            throw new InvalidOperationException($"Failed to remove existing claims for user '{userId}': {errors}");
                        }
                    }

                    var newClaims = new List<Claim>
                    {
                        new Claim(JwtClaimTypes.GivenName, request.FirstName),
                        new Claim(JwtClaimTypes.FamilyName, request.LastName),
                        new Claim(JwtClaimTypes.Name, $"{request.FirstName} {request.LastName}".Trim()),
                        new Claim(CommerceClaims.CommerceRole, request.Role)
                    };

                    if (newClaims.Any())
                    {
                        var addClaimsResult = await _userRepository.AddUserClaimsAsync(existingUser, newClaims);
                        if (!addClaimsResult.Succeeded)
                        {
                            var errors = string.Join(", ", addClaimsResult.Errors.Select(e => e.Description));
                            throw new InvalidOperationException($"Failed to add updated claims for user '{userId}': {errors}");
                        }
                    }

                    await transaction.CommitAsync();

                    // After successful update, send email verification if needed
                    if (isEmailChanging)
                    {
                        await SendEmailChangeConfirmationAsync(existingUser, request.Email, request.baseUrl);
                    }

                    return new UserUpdateResponse
                    {
                        UserName = existingUser.UserName,
                        Message = "User updated successfully" +
                            (isEmailChanging ? ". Please verify your new email address." : "")
                    };
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            });
        }

        public async Task<List<RoleResponse>> GetRoleNamesAsync()
        {
            var roles = await _userRepository.GetRolesAsync();
            return roles.Select(r => new RoleResponse { Id = r.Id, Name = r.Name }).ToList();
        }

        public async Task<List<TenantResponse>> GetTenantsAsync()
        {
            var tenants = await GetAllTenantsAsync();
            if (tenants == null || !tenants.Any())
            {
                return new List<TenantResponse>();
            }

            var tenantList = tenants.Select(tenant => new TenantResponse
            {
                Id = tenant.Id.ToString(),
                Name = tenant.Name
            }).ToList();

            return tenantList;
        }

        public async Task<PaginatedUsersResponse> FilterUsersAsync(UserFilterRequest request, string currentUserId, string currentUserRole, string currentUserTenants)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request), "Filter request cannot be null");
            }

            int page = request.Page < 1 ? 1 : request.Page;
            int pageSize = request.PageSize < 1 ? 20 : request.PageSize;

            var (users, totalCount) = await _userRepository.GetFilteredUsersPaginatedAsync(
                request.Role,
                request.TenantName,
                request.UserName,
                page,
                pageSize);

            // Filter users based on tenant access
            var filteredUsers = await FilterUsersByTenantAccessAsync(users, currentUserId, currentUserRole, currentUserTenants);

            var usersResponse = await BuildUsersResponseAsync(filteredUsers);
            var filteredCount = usersResponse.Count;

            return new PaginatedUsersResponse(usersResponse, filteredCount, page, pageSize);
        }

        public async Task<bool> UpdateUserAccountActivation(string userId, UpdateUserAccountActivationRequest request, string refreshTokenKey)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new ArgumentException("UserId cannot be null or empty", nameof(userId));
            }

            if (request == null)
            {
                throw new ArgumentNullException(nameof(request), "Activation request cannot be null");
            }

            var grant = await _persistedGrantStore.GetAsync(refreshTokenKey);

            if (grant?.SubjectId == userId)
            {
                throw new InvalidOperationException($"Cannot change activation status for currently logged in user '{userId}'");
            }

            var user = await _userRepository.FindByIdAsync(userId);

            if (user == null)
            {
                throw new InvalidOperationException($"User not found with ID: {userId}");
            }

            // Check if we're activating a previously inactive account
            if (request.status && !user.IsActive)
            {
                await ResetPasswordAndSendActivationEmailAsync(user, request.baseUrl);
            }

            user.IsActive = request.status;

            var updateResult = await _userRepository.UpdateUserAsync(user);

            if (updateResult.Succeeded)
            {
                await InvalidateUserCacheAsync(userId);
            }

            return updateResult.Succeeded;
        }

        public async Task<bool> IsUserActiveAsync(string userId)
        {
            if (string.IsNullOrEmpty(userId))
            {
                return false;
            }

            if (_cache.TryGetValue(userId, out bool cached))
            {
                return cached;
            }

            var user = await _userRepository.FindByIdAsync(userId);

            if (user == null)
            {
                return false;
            }

            bool isActive = user.IsActive;

            _cache.Set(userId, isActive, _cacheDuration);

            return isActive;
        }

        public async Task<bool> ValidateUserAccessAsync(string currentUserRole, string currentUserTenants, string targetUserTenantId)
        {
            //// Use async version
            //if (await _roleManagementService.IsCrossTenantRoleAsync(currentUserRole))
            //{
            //    return true; // Cross-tenant roles can access any tenant
            //}

            // Tenant-scoped roles can only access their assigned tenants
            var currentTenantIds = ParseTenantIds(currentUserTenants);
            var targetTenantIds = ParseTenantIds(targetUserTenantId);

            return targetTenantIds.Any(tid => currentTenantIds.Contains(tid));
        }

        public async Task<List<RoleResponse>> FilterRolesByPermissionAsync(List<RoleResponse> allRoles, string currentUserRole)
        {
            if (string.IsNullOrEmpty(currentUserRole))
            {
                return new List<RoleResponse>();
            }

            var assignableRoles = await _roleManagementService.GetRolesAssignableByAsync(currentUserRole);
            var assignableRoleNames = new HashSet<string>(
                assignableRoles.Select(r => r.Name),
                StringComparer.OrdinalIgnoreCase
            );

            return allRoles
                .Where(r => assignableRoleNames.Contains(r.Name))
                .ToList();
        }

        public async Task<List<TenantResponse>> FilterTenantsByAccessAsync(
            List<TenantResponse> allTenants,
            string currentUserId,
            string currentUserRole,
            string currentUserTenants)
        {
            if (allTenants == null || !allTenants.Any())
            {
                return new List<TenantResponse>();
            }

            // Check if user has cross-tenant view permission
            var permissions = await _permissionService.GetUserPermissionsAsync(currentUserId);

            // ViewAny permission is only returned if role has IsCrossTenant = true
            if (permissions.Contains(Permissions.Users.ViewAny))
            {
                return allTenants; // Can see all tenants
            }

            // Tenant-scoped roles can only see their assigned tenants
            var tenantIds = ParseTenantIds(currentUserTenants);
            return allTenants
                .Where(t => tenantIds.Contains(t.Id.ToLower()))
                .ToList();
        }

        /// <summary>
        /// Get all users assigned to a specific role
        /// </summary>
        public async Task<List<UsersResponse>> GetUsersByRoleAsync(string roleName)
        {
            if (string.IsNullOrWhiteSpace(roleName))
            {
                return new List<UsersResponse>();
            }

            var usersInRole = await _userRepository.GetUsersInRoleAsync(roleName);

            if (usersInRole == null || !usersInRole.Any())
            {
                return new List<UsersResponse>();
            }

            return await BuildUsersResponseAsync(usersInRole);
        }

        public async Task<bool> SoftDeleteUserAsync(string userId, string currentUserId, string currentUserRole, string currentUserTenants)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new ArgumentException("UserId cannot be null or empty", nameof(userId));
            }

            var user = await _userRepository.FindByIdAsync(userId);
            if (user == null)
            {
                throw new InvalidOperationException($"User not found with ID: {userId}");
            }

            if (user.IsActive)
            {
                throw new InvalidOperationException($"Cannot delete an active user '{userId}'. Deactivate the user first.");
            }

            user.IsDeleted = true;

            var updateResult = await _userRepository.UpdateUserAsync(user);
            if (updateResult.Succeeded)
            {
                await InvalidateUserCacheAsync(userId);
            }

            return updateResult.Succeeded;
        }

        #region Private Helper Methods

        private Task InvalidateUserCacheAsync(string userId)
        {
            _cache.Remove(userId);
            return Task.CompletedTask;
        }

        private async Task<List<UsersResponse>> BuildUsersResponseAsync(List<ApplicationUser> users)
        {
            if (users == null)
            {
                return new List<UsersResponse>();
            }

            var usersResponse = new List<UsersResponse>();

            foreach (var user in users)
            {
                var role = await _userRepository.GetUserRoleAsync(user);
                var claims = await _userRepository.GetUserClaimsAsync(user);

                usersResponse.Add(new UsersResponse
                {
                    UserId = user.Id,
                    FirstName = claims.FirstOrDefault(c => c.Type == JwtClaimTypes.GivenName)?.Value,
                    LastName = claims.FirstOrDefault(c => c.Type == JwtClaimTypes.FamilyName)?.Value,
                    UserName = user.UserName,
                    Email = user.Email,
                    IsEmailConfirmed = user.EmailConfirmed,
                    IsActive = user.IsActive,
                    Phone = user.PhoneNumber,
                    Role = role,
                    TenantId = claims.FirstOrDefault(c => c.Type == CommerceClaims.ValidTenants)?.Value,
                    TenantName = claims.FirstOrDefault(c => c.Type == CommerceClaims.ValidTenantNames)?.Value
                });
            }

            return usersResponse;
        }

        private async Task<List<Tenant>> GetAllTenantsAsync()
        {
            var url = $"{_options.Value.CommerceUrl?.TrimEnd('/')}/v0/Tenant/GetAllTenants";
            var response = await _httpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"Failed to retrieve tenants from API. Status: {response.StatusCode}, Reason: {response.ReasonPhrase}");
            }

            var data = await response.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(data))
            {
                return null;
            }

            try
            {
                var tenants = JsonConvert.DeserializeObject<List<Tenant>>(data);
                return tenants;
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException("Failed to deserialize tenants response from Commerce API endpoint 'v0/Tenant/GetAllTenants'", ex);
            }
        }

        private async Task ResetPasswordAndSendActivationEmailAsync(ApplicationUser user, string baseUrl)
        {
            var token = await _userRepository.GeneratePasswordResetTokenAsync(user);
            var randomPassword = Guid.NewGuid().ToString("N") + "!Aa1";

            await _userRepository.ResetPasswordAsync(user, token, randomPassword);

            var callBackUrl = await _urlTokenService.GenerateEncodedUrlStringAsync(user.Email, baseUrl);

            var mailRequest = new MailRequest
            {
                Email = user.Email,
                Template = "AccountReactivationTemplate",
                Subject = "Your account has been reactivated",
                Placeholders = new Dictionary<string, string>
                {
                    { "callbackUrl", callBackUrl }
                }
            };

            var emailResult = await _emailService.SendEmailAsync(mailRequest);
            if (!emailResult.Success)
            {
                throw new InvalidOperationException($"Failed to send account reactivation email to '{user.Email}'");
            }
        }

        private async Task SendEmailChangeConfirmationAsync(ApplicationUser user, string newEmail, string baseUrl)
        {
            var callBackUrl = await _urlTokenService.GenerateEncodedUrlStringAsync(newEmail, baseUrl);

            var mailRequest = new MailRequest
            {
                Email = newEmail,
                Template = "EmailChangeConfirmationTemplate",
                Subject = "Confirm your email address",
                Placeholders = new Dictionary<string, string>
                {
                    { "callbackUrl", callBackUrl }
                }
            };

            var emailResult = await _emailService.SendEmailAsync(mailRequest);
            if (!emailResult.Success)
            {
                throw new InvalidOperationException($"Failed to send email change confirmation to '{newEmail}'");
            }
        }

        private async Task<List<ApplicationUser>> FilterUsersByTenantAccessAsync(
            List<ApplicationUser> users,
            string currentUserId,
            string currentUserRole,
            string currentUserTenants)
        {
            // Check if user has cross-tenant view permission
            var permissions = await _permissionService.GetUserPermissionsAsync(currentUserId);

            // ViewAny permission is only returned if role has IsCrossTenant = true
            if (permissions.Contains(Permissions.Users.ViewAny))
            {
                return users; // Can see all users
            }

            // Tenant-scoped roles can only see users from their tenants
            var tenantIds = ParseTenantIds(currentUserTenants);
            var filteredUsers = new List<ApplicationUser>();

            foreach (var user in users)
            {
                var userClaims = await _userRepository.GetUserClaimsAsync(user);
                var userTenantsClaim = userClaims.FirstOrDefault(c => c.Type == CommerceClaims.ValidTenants)?.Value;
                var userTenantIds = ParseTenantIds(userTenantsClaim);

                if (userTenantIds.Any(tid => tenantIds.Contains(tid)))
                {
                    filteredUsers.Add(user);
                }
            }

            return filteredUsers;
        }

        private List<string> ParseTenantIds(string tenantIdsJson)
        {
            if (string.IsNullOrWhiteSpace(tenantIdsJson))
            {
                return new List<string>();
            }

            try
            {
                // Direct deserialization should work for properly formatted JSON
                var tenantIds = JsonConvert.DeserializeObject<List<string>>(tenantIdsJson);
                if (tenantIds != null && tenantIds.Any())
                {
                    return tenantIds
                        .Where(id => !string.IsNullOrWhiteSpace(id))
                        .Select(id => id.Trim().ToLower())
                        .ToList();
                }
            }
            catch
            {
                // Fallback for non-JSON values (e.g., single tenant_id claim)
            }

            var trimmed = tenantIdsJson.Trim();

            if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
            {
                return new List<string>();
            }

            if (trimmed.StartsWith("\"") && trimmed.EndsWith("\""))
            {
                trimmed = trimmed.Substring(1, trimmed.Length - 2);
            }

            if (string.IsNullOrWhiteSpace(trimmed))
            {
                return new List<string>();
            }

            return new List<string> { trimmed.ToLower() };
        }

        #endregion
    }
}