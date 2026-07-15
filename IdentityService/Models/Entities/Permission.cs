using System;
using System.ComponentModel.DataAnnotations;

namespace IdentityService.Models.Entities
{
    // Represents a system permission
    public class Permission
    {
        // Auto-increment ID (not primary key)
        public int Id { get; set; }

        // Primary key
        [Key]
        [Required]
        [MaxLength(100)]
        public string PermissionKey { get; set; }

        //Class we add permissions for
        [Required]
        [MaxLength(50)]
        public string Area { get; set; }

        //Permission Type (eg. "View", "Create")
        [Required]
        [MaxLength(50)]
        public string Action { get; set; }

        [MaxLength(500)]
        public string Description { get; set; }

        //When this permission was created
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        //When this permission was last updated
        public DateTime? UpdatedAt { get; set; }

        //Whether this permission is active
        public bool IsActive { get; set; } = true;
    }
}
