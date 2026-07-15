using Identity2.Controllers.Dto.Email;
using System.Threading.Tasks;

namespace Identity2.Services.Interfaces
{
    public interface IEmailService
    {
        Task<EmailResponse> SendEmailAsync(MailRequest request);
    }
}
