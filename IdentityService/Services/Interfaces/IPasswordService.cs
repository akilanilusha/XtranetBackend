using IdentityService.Controllers.Dto.PasswordReset;
using System.Threading.Tasks;

namespace IdentityService.Services.Interfaces
{
    public interface IPasswordService
    {
        Task<CommonResponse> RequestPasswordResetAsync(PasswordRestRequest request);
        Task<CommonResponse> ProcessPasswordOperationAsync(PasswordOperationRequest request);
        Task<CommonResponse> ChangePasswordAsync(PasswordChangeRequest request, string userId);
    }
}
