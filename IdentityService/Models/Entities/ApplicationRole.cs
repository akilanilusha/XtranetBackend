using Microsoft.AspNetCore.Identity;
using System;
using System.ComponentModel.DataAnnotations;

namespace IdentityService.Models.Entities
{
    /// <summary>
    /// Extended role model with hierarchy and metadata for dynamic role management
    /// </summary>
    public class ApplicationRole : IdentityRole
    {
        // Name

        // Normalized Name 

        /// <summary>
        /// Hierarchy level (0 = highest privilege, higher numbers = lower privilege)
        /// </summary>
        [Required]
        public int HierarchyLevel { get; set; }

        /// <summary>
        /// Human-readable display name for UI
        /// </summary>
        [Required]
        [MaxLength(100)]
        public string DisplayName { get; set; }

        /// <summary>
        /// Description of role purpose and capabilities
        /// </summary>
        [MaxLength(500)]
        public string Description { get; set; }

        /// <summary>
        /// Whether this role has cross-tenant access
        /// </summary>
        public bool IsCrossTenant { get; set; }

        /// <summary>
        /// Whether this role can be assigned to users by other admins
        /// </summary>
        public bool IsAssignable { get; set; }

        /// <summary>
        /// Whether this role is currently active
        /// </summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// Date and time when the role was created (UTC)
        /// </summary>
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Date and time when the role was last updated (UTC)
        /// </summary>
        public DateTime? UpdatedAt { get; set; }

    }
}
