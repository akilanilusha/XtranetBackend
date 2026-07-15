using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace IdentityService.Models.Entities
{

    public enum TenantType
    {
        Supplier,
        OTA,
        Internal,
    }
    public class Tenant
    {
        [Key]
        public string Id { get; set; }= Guid.NewGuid().ToString();
        [Required]
        public TenantType TenantType { get; set; }
        [Required]
        public string TenantName { get; set; }= string.Empty;
        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
        [Required]
        public bool IsActive { get; set; }=true;
        // Navigation
        public ICollection<UserTenantRole> UserTenantRoles { get; set; } = new List<UserTenantRole>();

    }
}
