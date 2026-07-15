using IdentityService.Controllers.Dto.Email;
using System.Threading.Tasks;

namespace IdentityService.Services.Interfaces
{
    public interface IEmailService
    {
        Task<EmailResponse> SendEmailAsync(MailRequest request);
    }
}
