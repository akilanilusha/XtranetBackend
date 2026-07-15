using IdentityService.Models.Entities;
using System;
using System.ComponentModel.DataAnnotations;

namespace IdentityService.Controllers.Dto.Tenant
{
    public class CreateTenantRequest
    {
        [Required]
        [MaxLength(200)]
        public string TenantName { get; set; }

        [Required]
        public TenantType TenantType { get; set; }
    }

    public class TenantUpdateDto
    {
        [Required]
        [MaxLength(200)]
        public string TenantName { get; set; }

        [Required]
        public TenantType TenantType { get; set; }

        public bool IsActive { get; set; } = true;
    }

    public class AssignTenantRoleRequest
    {
        [Required]
        public string RoleId { get; set; }
    }

    /// <summary>
    /// Slim projection of a UserTenantRole assignment — never expose the
    /// ApplicationUser entity directly here, it carries PasswordHash/SecurityStamp.
    /// </summary>
    public class TenantUserAssignmentResponse
    {
        public string UserId { get; set; }
        public string UserName { get; set; }
        public string RoleId { get; set; }
        public string RoleName { get; set; }
        public DateTime AssignedAt { get; set; }
    }
}
