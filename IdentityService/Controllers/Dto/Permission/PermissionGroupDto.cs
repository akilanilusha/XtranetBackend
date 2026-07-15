using System.Collections.Generic;

namespace IdentityService.Controllers.Dto.Permission
{
    public class PermissionGroupDto
    {
        public string Area { get; set; }
        public List<RolePermissionCheckboxDto> Permissions { get; set; }
    }
}
