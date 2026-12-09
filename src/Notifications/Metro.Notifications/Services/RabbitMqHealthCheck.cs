using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Metro.Notifications.Services
{
    public interface IRabbitMqHealthProbe
    {
        Task CheckConnectivityAsync(NotificationRabbitMqOptions options, CancellationToken cancellationToken);
    }

    public sealed class RabbitMqConnectionHealthProbe : IRabbitMqHealthProbe
    {
        public async Task CheckConnectivityAsync(NotificationRabbitMqOptions options, CancellationToken cancellationToken)
        {
            var factory = new ConnectionFactory
            {
                HostName = options.HostName,
                Port = options.Port,
                UserName = options.UserName,
                Password = options.Password,
                VirtualHost = options.VirtualHost,
                RequestedConnectionTimeout = TimeSpan.FromSeconds(3)
            };

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(3));

            await using var connection = await factory.CreateConnectionAsync(timeoutCts.Token);
        }
    }

    public sealed class RabbitMqHealthCheck : IHealthCheck
    {
        private readonly NotificationRabbitMqOptions _options;
        private readonly IRabbitMqHealthProbe _probe;

        public RabbitMqHealthCheck(
            IOptions<NotificationRabbitMqOptions> options,
            IRabbitMqHealthProbe probe)
        {
            _options = options.Value;
            _probe = probe;
        }

        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = default)
        {
            if (!_options.Enabled || string.IsNullOrWhiteSpace(_options.HostName))
            {
                return HealthCheckResult.Healthy("RabbitMQ consumer is disabled or not configured (standby mode).");
            }

            try
            {
                await _probe.CheckConnectivityAsync(_options, cancellationToken);
                return HealthCheckResult.Healthy("RabbitMQ broker is reachable.");
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                return HealthCheckResult.Unhealthy("RabbitMQ broker is unreachable.", ex);
            }
        }
    }
}
