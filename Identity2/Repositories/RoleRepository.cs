using Identity2.Infrastructure.Repository;
using Identity2.Models;
using Identity2.Models.Entities;
using Identity2.Repositories.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using static Identity2.Models.CommerceApiResources;

namespace Identity2.Repositories
{
    public class RoleRepository : IRoleRepository
    {
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly ApplicationDbContext _context;

        public RoleRepository(RoleManager<ApplicationRole> roleManager, ApplicationDbContext context)
        {
            _roleManager = roleManager ?? throw new ArgumentNullException(nameof(roleManager));
            _context = context ?? throw new ArgumentNullException(nameof(context)); // Assign it here!
        }

        public async Task<List<ApplicationRole>> GetActiveRolesAsync()
        {
            var roles = await _roleManager.Roles
                .Where(r => r.IsActive)
                .OrderBy(r => r.HierarchyLevel)
                .ToListAsync();

            return roles;
        }

        public async Task<List<ApplicationRole>> GetRolesAsync()
        {
            var roles = await _roleManager.Roles
                .OrderBy(r => r.HierarchyLevel)
                .ToListAsync();

            return roles;
        }

        public async Task<ApplicationRole> CreateRoleAsync(ApplicationRole newRole)
        {
            if (newRole == null)
            {
                throw new ArgumentNullException(nameof(newRole));
            }

            var result = await _roleManager.CreateAsync(newRole);

            if (result.Succeeded)
            {
                return newRole;
            }

            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to create role '{newRole.Name}': {errors}");
        }

        public async Task<ApplicationRole> UpdateRoleAsync(ApplicationRole role)
        {
            if (role == null)
            {
                throw new ArgumentNullException(nameof(role));
            }

            // Set UpdatedAt timestamp
            role.UpdatedAt = DateTime.UtcNow;

            var result = await _roleManager.UpdateAsync(role);

            if (result.Succeeded)
            {
                return role;
            }

            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to update role '{role.Name}': {errors}");
        }

        public async Task<bool> RoleExistsAsync(string roleName)
        {
            if (string.IsNullOrWhiteSpace(roleName))
            {
                return false;
            }

            return await _roleManager.RoleExistsAsync(roleName);
        }

        public async Task<ApplicationRole> GetRoleByIdAsync(string roleId)
        {
            if (string.IsNullOrWhiteSpace(roleId))
            {
                throw new ArgumentException("Role ID cannot be null or empty", nameof(roleId));
            }

            return await _roleManager.FindByIdAsync(roleId);
        }

        public async Task<ApplicationRole> GetRoleByNameAsync(string roleName)
        {
            if (string.IsNullOrWhiteSpace(roleName))
            {
                throw new ArgumentException("Role ID cannot be null or empty", nameof(roleName));
            }

            return await _roleManager.FindByNameAsync(roleName);
        }

        public async Task<bool> IsHierarchyLevelInUseAsync(int hierarchyLevel, string excludeRoleId = null)
        {
            if (string.IsNullOrEmpty(excludeRoleId))
            {
                return await _roleManager.Roles.AnyAsync(r => r.HierarchyLevel == hierarchyLevel);
            }

            return await _roleManager.Roles.AnyAsync(r =>
                r.HierarchyLevel == hierarchyLevel && r.Id != excludeRoleId);
        }

        public async Task UpdateRolesAsync(IEnumerable<ApplicationRole> roles)
        {
            // EF Core 'UpdateRange' tracks all these entities as modified
            _context.Roles.UpdateRange(roles);

            // SaveChangesAsync commits all changes in a single transaction
            await _context.SaveChangesAsync();
        }

    }
}
