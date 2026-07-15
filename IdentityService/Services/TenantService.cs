using IdentityService.Models.Entities;
using IdentityService.Repositories.Interfaces;
using IdentityService.Services.Interfaces;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace IdentityService.Services
{
    public class TenantService : ITenantService
    {
        private readonly ITenantRepository _tenantRepository;
        private readonly ILogger<TenantService> _logger;

        public TenantService(
            ITenantRepository tenantRepository,
            ILogger<TenantService> logger)
        {
            _tenantRepository = tenantRepository ?? throw new ArgumentNullException(nameof(tenantRepository));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Current phase: only Platform_Admin may create tenants, of any TenantType.
        /// </summary>
        public Task<bool> CanCreateTenantAsync(SystemRole callerSystemRole)
        {
            return Task.FromResult(callerSystemRole == SystemRole.Platform_Admin);
        }

        public async Task<Tenant> CreateTenantAsync(Tenant newTenant, SystemRole callerSystemRole)
        {
            if (newTenant == null)
            {
                throw new ArgumentNullException(nameof(newTenant));
            }

            if (!await CanCreateTenantAsync(callerSystemRole))
            {
                _logger.LogWarning("SystemRole {SystemRole} attempted to create a tenant but is not authorized", callerSystemRole);
                throw new UnauthorizedAccessException(
                    $"SystemRole '{callerSystemRole}' is not authorized to create tenants. Only Platform_Admin can create tenants in this phase.");
            }

            var createdTenant = await _tenantRepository.CreateAsync(newTenant);

            _logger.LogInformation("Created new tenant: {TenantName} ({TenantType})", createdTenant.TenantName, createdTenant.TenantType);

            return createdTenant;
        }

        public Task<List<Tenant>> GetAllTenantsAsync()
        {
            return _tenantRepository.GetAllAsync();
        }

        public Task<List<Tenant>> GetActiveTenantsAsync()
        {
            return _tenantRepository.GetActiveTenantsAsync();
        }

        public Task<Tenant> GetTenantByIdAsync(string tenantId)
        {
            if (string.IsNullOrWhiteSpace(tenantId))
            {
                throw new ArgumentException("Tenant ID cannot be null or empty", nameof(tenantId));
            }

            return _tenantRepository.GetByIdAsync(tenantId);
        }

        public Task<List<Tenant>> GetTenantsByTypeAsync(TenantType tenantType)
        {
            return _tenantRepository.GetByTypeAsync(tenantType);
        }

        public Task<Tenant> UpdateTenantAsync(Tenant tenant)
        {
            if (tenant == null)
            {
                throw new ArgumentNullException(nameof(tenant));
            }

            return _tenantRepository.UpdateAsync(tenant);
        }
    }
}
