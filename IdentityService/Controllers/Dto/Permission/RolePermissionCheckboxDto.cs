namespace IdentityService.Controllers.Dto.Permission
{
    public class RolePermissionCheckboxDto
    {
        public string PermissionKey { get; set; }
        public string Description { get; set; }
        public string Action { get; set; }
        public bool IsAssigned { get; set; }
        public string Area { get; set; }
    }

}
