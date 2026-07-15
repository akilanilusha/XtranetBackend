using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace IdentityService.Controllers.Dto.Role
{
    // Role DTOs
    public class RoleDto
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public int HierarchyLevel { get; set; }
        public bool IsCrossTenant { get; set; }
        public bool IsAssignable { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class CreateRoleRequest
    {
        [Required]
        [MaxLength(256)]
        public string Name { get; set; }

        [Required]
        [MaxLength(100)]
        public string DisplayName { get; set; }

        [MaxLength(500)]
        public string Description { get; set; }

        [Required]
        public int HierarchyLevel { get; set; }

        public bool IsAssignable { get; set; } = true;
    }

    public class RoleUpdateDto
    {
        [Required]
        [MaxLength(100)]
        public string DisplayName { get; set; }

        [MaxLength(500)]
        public string Description { get; set; }

        [Required]
        public int HierarchyLevel { get; set; }

        public bool IsAssignable { get; set; } = true;

        public bool IsCrossTenant { get; set; } = false;
    }

    public class UpdateRoleHierarchyRequest
    {
        [Required]
        public string Name { get; set; }

        [Required]
        public int NewHierarchyLevel { get; set; }

    }

    public class AssignPermissionsToRoleRequest
    {
        [Required]
        public List<string> PermissionIds { get; set; }
    }

    public class RoleActivationRequest
    {
        [Required]
        public bool IsActive { get; set; }
    }
}

