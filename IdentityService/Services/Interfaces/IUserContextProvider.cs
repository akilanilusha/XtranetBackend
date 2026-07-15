using System.Threading.Tasks;

namespace IdentityService.Services.Interfaces
{
    public interface IUserContextProvider
    {
        string GetCurrentUserId();
        string GetCurrentUserRole();

        /// <summary>
        /// Every tenant the current user has a role at, resolved via UserTenantRole
        /// and serialized as a JSON array string (same shape the old ValidTenants
        /// claim used) so existing consumers keep working unchanged.
        /// </summary>
        Task<string> GetCurrentUserTenantsAsync();

        Task<(string userId, string role, string tenants)> GetCurrentUserContextAsync();
    }
}
