using System.ComponentModel.DataAnnotations;

namespace Identity2.Controllers.Dto.UserManage
{
    public class UserCreateRequest
    {
        public string FirstName { get; set; }
        public string LastName { get; set; }
        [Required(ErrorMessage = "Username is required")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "Username must be between 2 and 100 characters")]
        public string UserName { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public string TenantId { get; set; }
        public string TenantName { get; set; }
        public string Role { get; set; }
        public string ClientCallBackUrl { get; set; } // URL of the client application to handle password setup
    }
}
