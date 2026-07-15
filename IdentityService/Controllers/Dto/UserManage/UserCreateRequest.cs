using System.ComponentModel.DataAnnotations;

namespace IdentityService.Controllers.Dto.UserManage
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

        /// <summary>
        /// Tenant to assign the user's role at. Omit for a global/cross-tenant
        /// role (UserTenantRole.TenantId = null).
        /// </summary>
        public string TenantId { get; set; }

        /// <summary>
        /// Name of the role to assign at TenantId (or globally, if TenantId is omitted).
        /// </summary>
        public string Role { get; set; }
        public string ClientCallBackUrl { get; set; } // URL of the client application to handle password setup
    }
}
