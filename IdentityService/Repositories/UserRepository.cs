using IdentityService.Infrastructure.Repository;
using IdentityService.Models;
using IdentityService.Models.Entities;
using IdentityService.Repositories.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace IdentityService.Repositories
{
    public class UserRepository : IUserRepository
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _context;

        public UserRepository(UserManager<ApplicationUser> userManager, ApplicationDbContext context)
        {
            _userManager = userManager;
            _context = context;
        }

        public ApplicationDbContext DbContext => _context;

        public async Task<ApplicationUser> FindByEmailAsync(string email)
        {
            return await _userManager.FindByEmailAsync(email);
        }

        public async Task<ApplicationUser> FindByNameAsync(string userName)
        {
            return await _userManager.FindByNameAsync(userName);
        }

        public async Task<ApplicationUser> FindByIdAsync(string userId)
        {
            return await _userManager.FindByIdAsync(userId);
        }

        public async Task<string> GeneratePasswordResetTokenAsync(ApplicationUser user)
        {
            return await _userManager.GeneratePasswordResetTokenAsync(user);
        }

        public async Task<IdentityResult> ResetPasswordAsync(ApplicationUser user, string token, string newPassword)
        {
            return await _userManager.ResetPasswordAsync(user, token, newPassword);
        }

        public async Task<bool> VerifyPasswordResetTokenAsync(ApplicationUser user, string token)
        {
            return await _userManager.VerifyUserTokenAsync(user, TokenOptions.DefaultProvider, "ResetPassword", token);
        }

        public async Task<IdentityResult> UpdateUserAsync(ApplicationUser user)
        {
            return await _userManager.UpdateAsync(user);
        }

        public async Task<bool> CheckPasswordAsync(ApplicationUser user, string newPassword)
        {
            return await _userManager.CheckPasswordAsync(user, newPassword);
        }

        public async Task<IdentityResult> CreateUserAsync(ApplicationUser user)
        {
            return await _userManager.CreateAsync(user);
        }

        public async Task<IdentityResult> AddToRoleAsync(ApplicationUser user, string role)
        {
            return await _userManager.AddToRoleAsync(user, role);
        }

        public async Task<IdentityResult> AddUserClaimsAsync(ApplicationUser user, IEnumerable<Claim> claims)
        {
            return await _userManager.AddClaimsAsync(user, claims);
        }

        public async Task<IDbContextTransaction> BeginTransactionAsync()
        {
            return await _context.Database.BeginTransactionAsync();
        }

        public async Task<List<Claim>> GetUserClaimsAsync(ApplicationUser user)
        {
            var userClaims = await _userManager.GetClaimsAsync(user);
            return userClaims.ToList();
        }

        public async Task<string> GetUserRoleAsync(ApplicationUser user)
        {
            var userRoles = await _userManager.GetRolesAsync(user);
            return userRoles.FirstOrDefault();
        }

        public async Task<IdentityResult> RemoveFromRoleAsync(ApplicationUser user, string role)
        {
            return await _userManager.RemoveFromRoleAsync(user, role);
        }

        public async Task<IdentityResult> RemoveUserClaimsAsync(ApplicationUser user, IEnumerable<Claim> claims)
        {
            return await _userManager.RemoveClaimsAsync(user, claims);
        }

        public async Task<List<ApplicationRole>> GetRolesAsync()
        {
            return await _context.Roles.ToListAsync();
        }

        public async Task<(List<ApplicationUser>, int)> GetUsersByTenantsPaginatedAsync(
            List<string> allowedTenantIds,
            int page,
            int pageSize)
        {
            var query = _context.Users.Where(u => !u.IsDeleted).AsQueryable();

            // FILTERING HAPPENS HERE (IN SQL)
            if (allowedTenantIds != null && allowedTenantIds.Any())
            {
                // Assuming you have a UserClaims table join or similar
                // This is pseudo-code; adjust to your exact EF Core structure
                query = query.Where(u => _context.UserClaims.Any(c =>
                    c.UserId == u.Id &&
                    c.ClaimType == AppClaims.ValidTenants &&
                    // Check if the claim value (JSON array) contains any of the allowed IDs
                    // Note: JSON searching in EF Core can be tricky. 
                    // Ideally, normalize this relationship or use a LIKE query if simple strings
                    allowedTenantIds.Any(id => c.ClaimValue.Contains(id))
                ));
            }

            var totalCount = await query.CountAsync();

            var users = await query
                .OrderBy(u => u.UserName) // Always order for consistent pagination
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (users, totalCount);
        }

        public async Task<(List<ApplicationUser> users, int totalCount)> GetFilteredUsersPaginatedAsync(
            string role,
            string tenantName,
            string userName,
            int page,
            int pageSize)
        {
            var query = _context.Users.Where(u => !u.IsDeleted).AsQueryable();

            // Filter by userName
            if (!string.IsNullOrWhiteSpace(userName))
            {
                query = query.Where(u => u.UserName.ToLower().Contains(userName.ToLower()));
            }

            // Filter by role
            if (!string.IsNullOrWhiteSpace(role))
            {
                var usersInRole = await _userManager.GetUsersInRoleAsync(role);
                var userIdsInRole = usersInRole.Select(u => u.Id).ToHashSet();
                query = query.Where(u => userIdsInRole.Contains(u.Id));
            }

            // Filter by tenantName
            if (!string.IsNullOrWhiteSpace(tenantName))
            {
                var userClaims = _context.UserClaims
                    .Where(uc => uc.ClaimType == AppClaims.ValidTenantNames && uc.ClaimValue.ToLower().Contains(tenantName.ToLower()))
                    .Select(uc => uc.UserId)
                    .Distinct();
                query = query.Where(u => userClaims.Contains(u.Id));
            }

            // Get total count before pagination
            var totalCount = await query.CountAsync();

            // Apply pagination
            var users = await query
                .OrderBy(u => u.UserName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (users, totalCount);
        }

        /// <summary>
        /// Get all users assigned to a specific role
        /// </summary>
        public async Task<List<ApplicationUser>> GetUsersInRoleAsync(string roleName)
        {
            if (string.IsNullOrWhiteSpace(roleName))
            {
                return new List<ApplicationUser>();
            }

            var usersInRole = await _userManager.GetUsersInRoleAsync(roleName);
            return usersInRole.ToList();
        }
    }
}
