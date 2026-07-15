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
    public class TenantRepository : ITenantRepository
    {
        private readonly ApplicationDbContext _context;

        public TenantRepository(ApplicationDbContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        public async Task<List<Tenant>> GetAllAsync()
        {
            return await _context.Tenants
                .OrderBy(t => t.TenantName)
                .ToListAsync();
        }

        public async Task<List<Tenant>> GetActiveTenantsAsync()
        {
            return await _context.Tenants
                .Where(t => t.IsActive)
                .OrderBy(t => t.TenantName)
                .ToListAsync();
        }

        public async Task<Tenant> GetByIdAsync(string tenantId)
        {
            if (string.IsNullOrWhiteSpace(tenantId))
            {
                throw new ArgumentException("Tenant ID cannot be null or empty", nameof(tenantId));
            }

            return await _context.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId);
        }

        public async Task<List<Tenant>> GetByTypeAsync(TenantType tenantType)
        {
            return await _context.Tenants
                .Where(t => t.TenantType == tenantType)
                .OrderBy(t => t.TenantName)
                .ToListAsync();
        }

        public async Task<Tenant> CreateAsync(Tenant tenant)
        {
            if (tenant == null)
            {
                throw new ArgumentNullException(nameof(tenant));
            }

            _context.Tenants.Add(tenant);
            await _context.SaveChangesAsync();

            return tenant;
        }

        public async Task<Tenant> UpdateAsync(Tenant tenant)
        {
            if (tenant == null)
            {
                throw new ArgumentNullException(nameof(tenant));
            }

            tenant.UpdatedAt = DateTime.UtcNow;

            _context.Tenants.Update(tenant);
            await _context.SaveChangesAsync();

            return tenant;
        }

        public async Task<bool> ExistsAsync(string tenantId)
        {
            if (string.IsNullOrWhiteSpace(tenantId))
            {
                return false;
            }

            return await _context.Tenants.AnyAsync(t => t.Id == tenantId);
        }
    }
}
