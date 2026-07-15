using System.ComponentModel.DataAnnotations;

namespace IdentityService.Controllers.Dto.PasswordReset
{
    // Base class for all password operations
    public abstract class PasswordOperationRequest
    {
        public string EncodedString { get; set; }

        [Required(ErrorMessage = "NewPassword is required")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Password is required")]
        public string NewPassword { get; set; }

        [Required(ErrorMessage = "NewPassword is required")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Password is required")]
        public string ConfirmPassword { get; set; }

        // Method that derived classes will implement differently
        public abstract string GetOperationName();
    }

    // For existing users resetting their password
    public class PasswordSetupReques : PasswordOperationRequest
    {
        public override string GetOperationName() => "password reset";
    }

    // For new users setting their first password
    public class PasswordSetupRequest : PasswordOperationRequest
    {
        public override string GetOperationName() => "initial password setup";
    }
}