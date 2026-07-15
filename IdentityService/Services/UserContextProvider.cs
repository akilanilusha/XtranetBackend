using IdentityModel;
using IdentityService.Models;
using IdentityService.Repositories.Interfaces;
using IdentityService.Services.Interfaces;
using Microsoft.AspNetCore.Http;
using Newtonsoft.Json;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace IdentityService.Services
{
    public class UserContextProvider : IUserContextProvider
    {
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IUserTenantRoleRepository _userTenantRoleRepository;

        public UserContextProvider(
            IHttpContextAccessor httpContextAccessor,
            IUserTenantRoleRepository userTenantRoleRepository)
        {
            _httpContextAccessor = httpContextAccessor;
            _userTenantRoleRepository = userTenantRoleRepository;
        }

        public string GetCurrentUserId()
        {
            return _httpContextAccessor.HttpContext?.User.FindFirstValue(JwtClaimTypes.Subject);
        }

        public string GetCurrentUserRole()
        {
            return _httpContextAccessor.HttpContext?.User.FindFirstValue(AppClaims.CommerceRole);
        }

        public async Task<string> GetCurrentUserTenantsAsync()
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId))
            {
                return null;
            }

            var tenants = await _userTenantRoleRepository.GetTenantsForUserAsync(userId);
            return JsonConvert.SerializeObject(tenants.Select(t => t.Id));
        }

        public async Task<(string userId, string role, string tenants)> GetCurrentUserContextAsync()
        {
            var userId = GetCurrentUserId();
            if (userId == null)
            {
                return (null, null, null);
            }

            var role = GetCurrentUserRole();
            var tenants = await GetCurrentUserTenantsAsync();

            return (userId, role, tenants);
        }
    }
}
