using System.Collections.Generic;

namespace IdentityService.Controllers.Dto.Email
{
    public class MailRequest
    {
        public string Email { get; set; }
        public string Template { get; set; }
        public string Subject { get; set; }
        public Dictionary<string, string> Placeholders { get; set; } = new();
    }
}
