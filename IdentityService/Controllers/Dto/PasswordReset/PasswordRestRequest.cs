namespace IdentityService.Controllers.Dto.PasswordReset
{
    public class PasswordRestRequest
    {
        public string Email { get; set; }
        public string ClientCallBackUrl { get; set; }
    }
}
