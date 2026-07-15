using IdentityService.Infrastructure.Repository;
using IdentityService.Models.Entities;
using IdentityService.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace IdentityService.Repositories
{
    public class UserTenantRoleRepository : IUserTenantRoleRepository
    {
        private readonly ApplicationDbContext _context;

        public UserTenantRoleRepository(ApplicationDbContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        public async Task<List<ApplicationRole>> GetRolesForUserAsync(string userId, string tenantId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return new List<ApplicationRole>();
            }

            var roles = await _context.UserTenantRoles
                .Include(utr => utr.Role)
                .Where(utr => utr.UserId == userId && (utr.TenantId == tenantId || utr.TenantId == null))
                .Select(utr => utr.Role)
                .ToListAsync();

            return roles
                .Where(r => r != null)
                .GroupBy(r => r.Id)
                .Select(g => g.First())
                .ToList();
        }

        public async Task<List<ApplicationRole>> GetAllRolesForUserAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return new List<ApplicationRole>();
            }

            var roles = await _context.UserTenantRoles
                .Include(utr => utr.Role)
                .Where(utr => utr.UserId == userId)
                .Select(utr => utr.Role)
                .ToListAsync();

            return roles
                .Where(r => r != null)
                .GroupBy(r => r.Id)
                .Select(g => g.First())
                .ToList();
        }

        public async Task<List<Tenant>> GetTenantsForUserAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return new List<Tenant>();
            }

            var tenants = await _context.UserTenantRoles
                .Include(utr => utr.Tenant)
                .Where(utr => utr.UserId == userId && utr.TenantId != null)
                .Select(utr => utr.Tenant)
                .ToListAsync();

            return tenants
                .Where(t => t != null)
                .GroupBy(t => t.Id)
                .Select(g => g.First())
                .ToList();
        }

        public async Task<List<UserTenantRole>> GetAssignmentsForTenantAsync(string tenantId)
        {
            if (string.IsNullOrWhiteSpace(tenantId))
            {
                return new List<UserTenantRole>();
            }

            return await _context.UserTenantRoles
                .Include(utr => utr.User)
                .Include(utr => utr.Role)
                .Where(utr => utr.TenantId == tenantId)
                .ToListAsync();
        }

        public async Task<UserTenantRole> AssignRoleAsync(string userId, string tenantId, string roleId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new ArgumentException("User ID cannot be null or empty", nameof(userId));
            }

            if (string.IsNullOrWhiteSpace(roleId))
            {
                throw new ArgumentException("Role ID cannot be null or empty", nameof(roleId));
            }

            var existing = await _context.UserTenantRoles
                .FirstOrDefaultAsync(utr => utr.UserId == userId && utr.TenantId == tenantId);

            if (existing != null)
            {
                existing.RoleId = roleId;
                existing.AssignedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();
                return existing;
            }

            var assignment = new UserTenantRole
            {
                UserId = userId,
                TenantId = tenantId,
                RoleId = roleId,
                AssignedAt = DateTime.UtcNow
            };

            _context.UserTenantRoles.Add(assignment);
            await _context.SaveChangesAsync();

            return assignment;
        }

        public async Task<bool> RemoveRoleAsync(string userId, string tenantId, string roleId)
        {
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(roleId))
            {
                return false;
            }

            var existing = await _context.UserTenantRoles
                .FirstOrDefaultAsync(utr => utr.UserId == userId && utr.TenantId == tenantId && utr.RoleId == roleId);

            if (existing == null)
            {
                return false;
            }

            _context.UserTenantRoles.Remove(existing);
            await _context.SaveChangesAsync();

            return true;
        }
    }
}
