using IdentityService.Models.Entities;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace IdentityService.Repositories.Interfaces
{
    public interface IUserTenantRoleRepository
    {
        /// <summary>
        /// Roles assigned to a user at a specific tenant, plus any global
        /// (TenantId == null) role assignment for that user — global roles
        /// (e.g. GlobalAdmin) are always included regardless of which
        /// tenantId was requested.
        /// </summary>
        Task<List<ApplicationRole>> GetRolesForUserAsync(string userId, string tenantId);

        /// <summary>
        /// Every role assigned to the user, anywhere — every tenant they belong
        /// to, plus their global role if any. Used for coarse "does this user
        /// have this permission at all" checks where no specific tenant is known
        /// (e.g. a policy-gated action whose target tenant comes from the request
        /// body, not the route). Callers needing a specific tenant's roles should
        /// use GetRolesForUserAsync(userId, tenantId) instead.
        /// </summary>
        Task<List<ApplicationRole>> GetAllRolesForUserAsync(string userId);

        /// <summary>
        /// Every real tenant (TenantId != null) the user has at least one role in.
        /// Replaces reading the ValidTenants claim.
        /// </summary>
        Task<List<Tenant>> GetTenantsForUserAsync(string userId);

        /// <summary>
        /// Every UserTenantRole assignment at a specific tenant, with User and
        /// Role navigation loaded — used to list "who has access to this tenant".
        /// </summary>
        Task<List<UserTenantRole>> GetAssignmentsForTenantAsync(string tenantId);

        /// <summary>
        /// Assigns a role to a user at a tenant (tenantId == null for a global/
        /// cross-tenant assignment). Since a user has at most one role per
        /// tenant, this upserts: if a row already exists for (userId, tenantId)
        /// its RoleId is replaced rather than adding a second row.
        /// </summary>
        Task<UserTenantRole> AssignRoleAsync(string userId, string tenantId, string roleId);

        /// <summary>
        /// Removes the (userId, tenantId) assignment, only if it currently
        /// points at roleId. Returns false if no matching row was found.
        /// </summary>
        Task<bool> RemoveRoleAsync(string userId, string tenantId, string roleId);
    }
}
