namespace IdentityService.Controllers.Dto.UserManage
{
    public class UsersResponse
    {
        public string UserId { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string UserName { get; set; }
        public string Email { get; set; }
        public bool IsEmailConfirmed { get; set; }
        public bool IsActive { get; set; }
        public string Phone { get; set; }
        public string Role { get; set; }
        public string TenantId { get; set; }
        public string TenantName { get; set; }
    }
}
