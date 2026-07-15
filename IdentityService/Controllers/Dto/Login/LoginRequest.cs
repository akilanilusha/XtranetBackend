using System.ComponentModel.DataAnnotations;

namespace IdentityService.Controllers.Dto.Login
{
    public class LoginRequest
    {
        [Required(ErrorMessage = "Username is required")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "Username must be between 2 and 100 characters")]
        public string Username { get; set; }

        [Required(ErrorMessage = "Password is required")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Password is required")]
        public string Password { get; set; }

        public bool RememberLogin { get; set; }
    }
}