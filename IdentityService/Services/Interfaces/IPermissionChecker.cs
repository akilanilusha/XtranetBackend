using System.Threading.Tasks;

namespace IdentityService.Services.Interfaces
{
    public interface IPermissionChecker
    {
        Task<bool> CanViewUsersAsync(string userId);
        Task<bool> CanCreateUserInTenantAsync(string userId, string userRole, string userTenants, string targetTenantId);
        Task<bool> CanDeactivateUserAsync(string userId, string userRole, string userTenants, string targetTenantId, string targetUserRole);
        Task<bool> CanAccessUserInTenantAsync(string userId, string userRole, string userTenants, string targetTenantId);
        Task<bool> CanUpdateUserAsync(string userId, string userRole, string userTenants, string targetTenantId, string targetUserRole);
    }
}