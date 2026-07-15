using System.Collections.Generic;

namespace IdentityService.Controllers.Dto.Permission

{
    public class AssignPermissionsToRoleDto
    {
        public string RoleId { get; set; }
        public List<string> PermissionKeys { get; set; }
    }

}
