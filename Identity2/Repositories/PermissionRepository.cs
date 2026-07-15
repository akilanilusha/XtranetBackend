using Identity2.Infrastructure.Repository;
using Identity2.Models.Entities;
using Identity2.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Identity2.Repositories
{
    public class PermissionRepository : IPermissionRepository
    {
        private readonly ApplicationDbContext _context;

        public PermissionRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<string>> GetUserPermissionsAsync(string userId)
        {
            // 1. Get Role IDs
            var userRoleIds = await _context.UserRoles
                .Where(ur => ur.UserId == userId)
                .Select(ur => ur.RoleId)
                .ToListAsync();

            if (!userRoleIds.Any()) return new List<string>();

            // 2. Get Permission Claims
            return await _context.RoleClaims
                .Where(rc => userRoleIds.Contains(rc.RoleId) && rc.ClaimType == "permission")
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