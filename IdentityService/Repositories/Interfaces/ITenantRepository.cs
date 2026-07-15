using IdentityService.Models.Entities;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace IdentityService.Repositories.Interfaces
{
    public interface ITenantRepository
    {
        Task<List<Tenant>> GetAllAsync();

        /// <summary>
        /// Get tenants where IsActive = true
        /// </summary>
        Task<List<Tenant>> GetActiveTenantsAsync();

        Task<Tenant> GetByIdAsync(string tenantId);

        Task<List<Tenant>> GetByTypeAsync(TenantType tenantType);

        /// <returns>The created tenant (null if failed)</returns>
        Task<Tenant> CreateAsync(Tenant tenant);

        Task<Tenant> UpdateAsync(Tenant tenant);

        Task<bool> ExistsAsync(string tenantId);
    }
}
