using Identity2.Models;
using Identity2.Services.Interfaces;
using IdentityModel;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace Identity2.Services
{
    public class UserContextProvider : IUserContextProvider
    {
        private readonly IHttpContextAccessor _httpContextAccessor;

        public UserContextProvider(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public string GetCurrentUserId()
        {
            return _httpContextAccessor.HttpContext?.User.FindFirstValue(JwtClaimTypes.Subject);
        }

        public string GetCurrentUserRole()
        {
            return _httpContextAccessor.HttpContext?.User.FindFirstValue(CommerceClaims.CommerceRole);
        }

        public string GetCurrentUserTenants()
        {
            var user = _httpContextAccessor.HttpContext?.User;
            if (user == null) return null;

            var validTenants = user.FindFirstValue(CommerceClaims.ValidTenants);
            if (!string.IsNullOrWhiteSpace(validTenants))
            {
                return validTenants;
            }

            return user.FindFirstValue("tenant_id");
        }

        public (string userId, string role, string tenants) GetCurrentUserContext()
        {
            var user = _httpContextAccessor.HttpContext?.User;
            if (user == null)
            {
                return (null, null, null);
            }

            var userId = user.FindFirstValue(JwtClaimTypes.Subject);
            var role = user.FindFirstValue(CommerceClaims.CommerceRole);
            var tenants = user.FindFirstValue(CommerceClaims.ValidTenants)
                         ?? user.FindFirstValue("tenant_id");

            return (userId, role, tenants);
        }
    }
}