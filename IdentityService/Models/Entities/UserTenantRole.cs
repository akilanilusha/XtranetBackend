using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace IdentityService.Models.Entities
{
    /// <summary>
    /// Replaces AspNetUserRoles as the authorization-relevant role assignment.
    /// A user has at most one role per tenant. TenantId == null represents a
    /// global / cross-tenant assignment (e.g. the seeded GlobalAdmin).
    /// Hierarchy is NOT stored here — it is inherited from ApplicationRole.HierarchyLevel
    /// via RoleId.
    /// </summary>
    public class UserTenantRole
    {
        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required]
        public string UserId { get; set; } = string.Empty;

        [ForeignKey(nameof(UserId))]
        public ApplicationUser? User { get; set; }

        // Nullable: null = global/cross-tenant role assignment
        public string? TenantId { get; set; }

        [ForeignKey(nameof(TenantId))]
        public Tenant? Tenant { get; set; }

        [Required]
        public string RoleId { get; set; } = string.Empty;

        // Points at the existing ApplicationRole (AspNetRoles) — HierarchyLevel
        // and permission claims live there, not on this table.
        [ForeignKey(nameof(RoleId))]
        public ApplicationRole? Role { get; set; }

        [Required]
        public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
    }
}
