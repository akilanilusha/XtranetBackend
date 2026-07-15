using IdentityService.Controllers.Dto.Permission;
using IdentityService.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;

[ApiController]
[Route("v0/[controller]")]
[Authorize(AuthenticationSchemes = "Bearer")]
public class RolePermissionsController : ControllerBase
{
    private readonly IRolePermissionService _rolePermissionService;

    public RolePermissionsController(IRolePermissionService rolePermissionService)
    {
        _rolePermissionService = rolePermissionService;

    }

    [HttpGet("all")]
    [Authorize(Policy = "CanViewRoles")]
    public async Task<IActionResult> GetAllPermissions()
    {
        var allPermissions = await _rolePermissionService.GetAllPermissionsAsync();
        return Ok(allPermissions);
    }



    [HttpGet("{roleId}")]
    [Authorize(Policy = "CanViewRoles")]
    public async Task<IActionResult> GetPermissionsForRole(string roleId)
    {
        var result = await _rolePermissionService.GetPermissionsForRoleAsync(roleId);
        return Ok(result);
    }

    [HttpPost("assign")]
    [Authorize(Policy = "CanEditRoles")]
    public async Task<IActionResult> AssignPermissions([FromBody] AssignPermissionsToRoleDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        await _rolePermissionService.AssignPermissionsAsync(dto);
        return Ok(new { message = "Permissions assigned successfully" });
    }
}
