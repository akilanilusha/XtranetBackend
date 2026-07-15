namespace IdentityService.Controllers.Dto.Token
{
    public class AuthTokenResponse
    {
        public string AccessToken { get; set; }
        public string RefreshTokenKey { get; set; }
        public int ExpiresIn { get; set; }
        public string TokenType { get; set; }
        public bool IsError { get; set; }
        public string Error { get; set; }
    }
}
