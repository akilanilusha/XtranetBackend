namespace IdentityService.Controllers.Dto.Login
{
    public class LoginResponseDto
    {
        public string UserId { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; }
    }
}
