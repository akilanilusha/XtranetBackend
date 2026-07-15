using IdentityService.Controllers.Dto.Permission;
using System.Collections.Generic;
using System.Threading.Tasks;

public interface IRolePermissionService
{
    Task<List<PermissionResponse>> GetAllPermissionsAsync();

    Task<List<PermissionGroupDto>> GetPermissionsForRoleAsync(string roleId);
    Task AssignPermissionsAsync(AssignPermissionsToRoleDto dto);
}
