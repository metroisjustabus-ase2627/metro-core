using Metro.Notifications.Services;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Metro.Notifications.Tests
{
    public class RabbitMqHealthCheckTests
    {
        [Fact]
        [Trait("Requirement", "NFR-OBS-01")]
        public async Task CheckHealthAsync_ReturnsHealthy_WhenRabbitMqIsDisabledOrUnconfigured()
        {
            var probe = new StubRabbitMqHealthProbe(shouldThrow: true);
            var disabledCheck = new RabbitMqHealthCheck(
                Options.Create(new NotificationRabbitMqOptions { Enabled = false, HostName = "rabbitmq" }),
                probe);
            var standbyCheck = new RabbitMqHealthCheck(
                Options.Create(new NotificationRabbitMqOptions { Enabled = true, HostName = "" }),
                probe);

            var disabledResult = await disabledCheck.CheckHealthAsync(new HealthCheckContext());
            var standbyResult = await standbyCheck.CheckHealthAsync(new HealthCheckContext());

            disabledResult.Status.ShouldBe(HealthStatus.Healthy);
            standbyResult.Status.ShouldBe(HealthStatus.Healthy);
            probe.CallCount.ShouldBe(0);
        }

        [Fact]
        [Trait("Requirement", "NFR-OBS-01")]
        public async Task CheckHealthAsync_ReturnsHealthy_WhenBrokerProbeSucceeds()
        {
            var probe = new StubRabbitMqHealthProbe(shouldThrow: false);
            var healthCheck = new RabbitMqHealthCheck(
                Options.Create(new NotificationRabbitMqOptions { Enabled = true, HostName = "rabbitmq", Port = 5672 }),
                probe);

            var result = await healthCheck.CheckHealthAsync(new HealthCheckContext());

            result.Status.ShouldBe(HealthStatus.Healthy);
            probe.CallCount.ShouldBe(1);
        }

        [Fact]
        [Trait("Requirement", "NFR-OBS-01")]
        public async Task CheckHealthAsync_ReturnsUnhealthy_WhenBrokerProbeFails()
        {
            var probe = new StubRabbitMqHealthProbe(shouldThrow: true);
            var healthCheck = new RabbitMqHealthCheck(
                Options.Create(new NotificationRabbitMqOptions { Enabled = true, HostName = "rabbitmq", Port = 5672 }),
                probe);

            var result = await healthCheck.CheckHealthAsync(new HealthCheckContext());

            result.Status.ShouldBe(HealthStatus.Unhealthy);
            result.Exception.ShouldNotBeNull();
            probe.CallCount.ShouldBe(1);
        }

        private sealed class StubRabbitMqHealthProbe : IRabbitMqHealthProbe
        {
            private readonly bool _shouldThrow;

            public StubRabbitMqHealthProbe(bool shouldThrow)
            {
                _shouldThrow = shouldThrow;
            }

            public int CallCount { get; private set; }

            public Task CheckConnectivityAsync(NotificationRabbitMqOptions options, CancellationToken cancellationToken)
            {
                CallCount++;
                if (_shouldThrow)
                {
                    throw new InvalidOperationException("Simulated RabbitMQ broker outage.");
                }

                return Task.CompletedTask;
            }
        }
    }
}
