namespace IdentityService.Controllers.Dto.Permission
{
    // DTO for permission data returned to clients
    public class PermissionResponse
    {
        public string PermissionKey { get; set; }
        public string Area { get; set; }
        public string Action { get; set; }
        public string Description { get; set; }

    }
}
