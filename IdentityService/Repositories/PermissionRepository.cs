using IdentityService.Infrastructure.Repository;
using IdentityService.Models;
using IdentityService.Models.Entities;
using IdentityService.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace IdentityService.Repositories
{
    public class PermissionRepository : IPermissionRepository
    {
        private readonly ApplicationDbContext _context;

        public PermissionRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Gets a user's GLOBAL permissions only — resolved from their
        /// cross-tenant UserTenantRole assignment (TenantId = null), if any.
        /// </summary>
        public async Task<List<string>> GetUserPermissionsAsync(string userId)
        {
            // 1. Get Role IDs (global/cross-tenant assignment only)
            var userRoleIds = await _context.UserTenantRoles
                .Where(utr => utr.UserId == userId && utr.TenantId == null)
                .Select(utr => utr.RoleId)
                .ToListAsync();

            if (!userRoleIds.Any()) return new List<string>();

            // 2. Get Permission Claims
            return await _context.RoleClaims
                .Where(rc => userRoleIds.Contains(rc.RoleId) && rc.ClaimType == AppClaims.Permission)
                .Select(rc => rc.ClaimValue)
                .Distinct()
                .ToListAsync();
        }



        public async Task<List<Permission>> GetAllAsync()
        {
            return await _context.Permissions
                .OrderBy(p => p.Area)
                .ThenBy(p => p.Action)
                .ToListAsync();
        }

        public async Task<List<Permission>> GetByAreaAsync(string area)
        {
            return await _context.Permissions
                .Where(p => p.Area == area)
                .OrderBy(p => p.Action)
                .ToListAsync();
        }

        public async Task<Permission> GetByKeyAsync(string permissionKey)
        {
            return await _context.Permissions
                .FirstOrDefaultAsync(p => p.PermissionKey == permissionKey);
        }

        public async Task<List<string>> GetUniqueAreasAsync()
        {
            return await _context.Permissions
                .Select(p => p.Area)
                .Distinct()
                .OrderBy(a => a)
                .ToListAsync();
        }
    }
}