using IdentityService.Infrastructure.Repository;
using IdentityService.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore.Storage;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;

namespace IdentityService.Repositories.Interfaces
{
    public interface IUserRepository
    {
        Task<ApplicationUser> FindByEmailAsync(string email);
        Task<ApplicationUser> FindByNameAsync(string userName);
        Task<ApplicationUser> FindByIdAsync(string userId);
        Task<string> GeneratePasswordResetTokenAsync(ApplicationUser user);
        Task<IdentityResult> ResetPasswordAsync(ApplicationUser user, string token, string newPassword);
        Task<bool> VerifyPasswordResetTokenAsync(ApplicationUser user, string token);
        Task<IdentityResult> UpdateUserAsync(ApplicationUser user);
        Task<bool> CheckPasswordAsync(ApplicationUser user, string newPassword);
        Task<IdentityResult> CreateUserAsync(ApplicationUser user);
        Task<IdentityResult> AddToRoleAsync(ApplicationUser user, string role);
        Task<IdentityResult> AddUserClaimsAsync(ApplicationUser user, IEnumerable<Claim> claims);
        Task<IDbContextTransaction> BeginTransactionAsync();
        ApplicationDbContext DbContext { get; }
        Task<List<Claim>> GetUserClaimsAsync(ApplicationUser user);
        Task<string> GetUserRoleAsync(ApplicationUser user);
        Task<IdentityResult> RemoveFromRoleAsync(ApplicationUser user, string role);
        Task<IdentityResult> RemoveUserClaimsAsync(ApplicationUser user, IEnumerable<Claim> claims);
        Task<List<ApplicationRole>> GetRolesAsync();
        Task<(List<ApplicationUser>, int)> GetUsersByTenantsPaginatedAsync(
            List<string> allowedTenantIds,
            int page,
            int pageSize
        );
        Task<(List<ApplicationUser> users, int totalCount)> GetFilteredUsersPaginatedAsync(
            string role,
            string tenantName,
            string userName,
            int page,
            int pageSize);

        /// <summary>
        /// Get all users assigned to a specific role
        /// </summary>
        Task<List<ApplicationUser>> GetUsersInRoleAsync(string roleName);
    }
}
