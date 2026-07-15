using IdentityService.Controllers.Dto.UserManage;
using IdentityService.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace IdentityService.Services.Interfaces
{
    public interface IUserService
    {
        Task<UserCreateResponse> CreateAsync(UserCreateRequest request, string currentUserRole, string currentUserTenants);
        Task<PaginatedUsersResponse> GetAllUsersAsync(int page, int pageSize, string currentUserId, string currentUserRole, string currentUserTenants, string userId, string currentTenantId = null);
        Task<UsersResponse> GetUserByIdAsync(string userId);
        Task<UserUpdateResponse> UpdateUserByIdAsync(string userId, UserUpdateRequest request);
        Task<List<RoleResponse>> GetRoleNamesAsync();
        Task<List<TenantResponse>> GetTenantsAsync();
        Task<PaginatedUsersResponse> FilterUsersAsync(UserFilterRequest request, string currentUserId, string currentUserRole, string currentUserTenants);
        Task<bool> UpdateUserAccountActivation(string userId, UpdateUserAccountActivationRequest request, string refreshTokenKey);
        Task<bool> IsUserActiveAsync(string userId);
        Task<bool> ValidateUserAccessAsync(string currentUserRole, string currentUserTenants, string targetUserTenantId);
        Task<List<RoleResponse>> FilterRolesByPermissionAsync(List<RoleResponse> allRoles, string currentUserRole);
        Task<List<TenantResponse>> FilterTenantsByAccessAsync(List<TenantResponse> allTenants, string currentUserId, string currentUserRole, string currentUserTenants);
        Task<List<UsersResponse>> GetUsersByRoleAsync(string roleName);
        Task<bool> SoftDeleteUserAsync(string userId, string currentUserId, string currentUserRole, string currentUserTenants);
    }
}
