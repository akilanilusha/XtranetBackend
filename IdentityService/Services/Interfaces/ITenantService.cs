using IdentityService.Models.Entities;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace IdentityService.Services.Interfaces
{
    public interface ITenantService
    {
        /// <summary>
        /// Business rule for tenant creation. Current phase: only Platform_Admin
        /// may create tenants of any TenantType — Accomm_Owner/Activity_Owner/
        /// Business_Staff cannot create tenants or accounts yet.
        /// </summary>
        Task<bool> CanCreateTenantAsync(SystemRole callerSystemRole);

        /// <summary>
        /// Create a new tenant. Throws UnauthorizedAccessException if
        /// callerSystemRole is not allowed to create tenants.
        /// </summary>
        Task<Tenant> CreateTenantAsync(Tenant newTenant, SystemRole callerSystemRole);

        Task<List<Tenant>> GetAllTenantsAsync();

        Task<List<Tenant>> GetActiveTenantsAsync();

        Task<Tenant> GetTenantByIdAsync(string tenantId);

        Task<List<Tenant>> GetTenantsByTypeAsync(TenantType tenantType);

        Task<Tenant> UpdateTenantAsync(Tenant tenant);
    }
}
