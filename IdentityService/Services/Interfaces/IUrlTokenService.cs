using System.Threading.Tasks;

namespace IdentityService.Services.Interfaces
{
    public interface IUrlTokenService
    {
        Task<string> GenerateEncodedUrlStringAsync(string email, string baseUrl);
        Task<bool> VerifyTokenAsync(string encodedString);
        (string UserName, string Token) DecodeTokenWithUserName(string encodedString);
    }
}