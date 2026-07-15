using Azure;
using Azure.Communication.Email;
using IdentityService.Controllers.Dto.Email;
using IdentityService.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;

namespace IdentityService.Services
{
    public class EmailService : IEmailService
    {
        private readonly EmailClient _emailClient;
        private readonly string _senderEmail;
        private readonly ILogger<EmailService> _logger;

        public EmailService(IConfiguration configuration, ILogger<EmailService> logger)
        {
            _logger = logger;
            var conn = configuration["AzureCommunicationServices:ConnectionString"];
            _senderEmail = configuration["AzureCommunicationServices:SenderEmail"];

            if (string.IsNullOrEmpty(conn))
            {
                _logger.LogError("Azure Communication Services connection string is missing");
                throw new InvalidOperationException("Email service configuration is incomplete");
            }

            _emailClient = new EmailClient(conn);
        }

        public async Task<EmailResponse> SendEmailAsync(MailRequest request)
        {
            if (string.IsNullOrEmpty(request.Email))
            {
                _logger.LogWarning("Email sending failed: Recipient email is empty");

                var response = new EmailResponse
                {
                    Success = false
                };

                return response;
            }

            var htmlTemplate = await GetTemplateContentAsync(request.Template);

            var htmlContent = htmlTemplate;
            if (request.Placeholders != null)
            {
                foreach (var kvp in request.Placeholders)
                {
                    htmlContent = htmlContent.Replace($"{{{kvp.Key}}}", kvp.Value);
                }
            }

            var content = new EmailContent(request.Subject) { Html = htmlContent };

            var message = new EmailMessage(_senderEmail, request.Email, content);

            try
            {
                await _emailClient.SendAsync(WaitUntil.Completed, message);
                _logger.LogInformation("Successfully sent email to {Email}", request.Email);

                var response = new EmailResponse
                {
                    Success = true
                };
                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Email send failed.");
                throw new InvalidOperationException("Failed to send email", ex);
            }
        }

        private async Task<string> GetTemplateContentAsync(string templateName)
        {
            try
            {
                var assembly = Assembly.GetExecutingAssembly();
                var resourceName = $"IdentityService.Templates.{templateName}.html";

                using var stream = assembly.GetManifestResourceStream(resourceName);
                if (stream == null)
                {
                    _logger.LogError("Template resource not found: {ResourceName}", resourceName);
                    throw new FileNotFoundException($"Email template '{templateName}' not found as embedded resource");
                }

                using var reader = new StreamReader(stream);
                return await reader.ReadToEndAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load email template: {TemplateName}", templateName);
                throw;
            }
        }
    }
}