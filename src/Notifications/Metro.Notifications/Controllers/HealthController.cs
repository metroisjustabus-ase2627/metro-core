using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Metro.Notifications.Controllers
{
    [ApiController]
    [AllowAnonymous]
    [Route("health")]
    public sealed class HealthController : ControllerBase
    {
        private readonly HealthCheckService _healthCheckService;
        private readonly IConfiguration _configuration;
        private readonly IHostEnvironment _environment;

        public HealthController(
            HealthCheckService healthCheckService,
            IConfiguration configuration,
            IHostEnvironment environment)
        {
            _healthCheckService = healthCheckService;
            _configuration = configuration;
            _environment = environment;
        }

        [HttpGet]
        public async Task<IActionResult> Get(CancellationToken cancellationToken)
        {
            var report = await _healthCheckService.CheckHealthAsync(cancellationToken: cancellationToken);
            var version = _configuration["APP_VERSION"]
                ?? Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? "dev";

            var payload = new
            {
                status = report.Status.ToString(),
                service = "metro-notifications",
                version,
                environment = _environment.EnvironmentName,
                totalDuration = report.TotalDuration.ToString(),
                checks = report.Entries.Select(entry => new
                {
                    name = entry.Key,
                    status = entry.Value.Status.ToString(),
                    description = entry.Value.Description,
                    duration = entry.Value.Duration.ToString()
                }).ToList()
            };

            var statusCode = report.Status == HealthStatus.Healthy
                ? StatusCodes.Status200OK
                : StatusCodes.Status503ServiceUnavailable;

            return new ObjectResult(payload) { StatusCode = statusCode };
        }
    }
}
