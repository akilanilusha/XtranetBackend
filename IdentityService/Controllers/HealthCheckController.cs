using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Reflection;

namespace IdentityService.Controllers
{
    [Route("v0/[controller]")]
    [ApiController]
    public class HealthCheckController : ControllerBase
    {
        [HttpGet("health")]
        public IActionResult Health()
        {
            var appVersion = Environment.GetEnvironmentVariable("APP_VERSION");

            if (string.IsNullOrWhiteSpace(appVersion))
            {
                var entry = Assembly.GetEntryAssembly() ?? typeof(HealthCheckController).Assembly;
                var infoVersion = entry.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
                appVersion = infoVersion ?? entry.GetName().Version?.ToString() ?? "unknown";
            }

            var buildId = Environment.GetEnvironmentVariable("BUILD_ID") ?? "unknown";
            var buildNumber = Environment.GetEnvironmentVariable("BUILD_NUMBER") ?? "unknown";

            return Ok(new
            {
                status = "UP",
                service = Environment.GetEnvironmentVariable("SERVICE_NAME") ?? "Unknown",

                version = appVersion,

                buildId = buildId,
                buildNumber = buildNumber,

                environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "unknown",

                timestamp = DateTime.UtcNow.ToString("o")
            });
        }
    }
}
