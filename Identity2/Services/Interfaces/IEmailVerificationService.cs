using Identity2.Controllers.Dto.PasswordReset;
using System.Threading.Tasks;

namespace Identity2.Services.Interfaces
{
    public interface IEmailVerificationService
    {
        /// <summary>
        /// Confirms a user's email address using a verification token
        /// </summary>
        /// <param name="token">The encoded verification token</param>
        /// <returns>Response indicating success or failure</returns>
        Task<CommonResponse> ConfirmEmailAsync(string token);
    }
}