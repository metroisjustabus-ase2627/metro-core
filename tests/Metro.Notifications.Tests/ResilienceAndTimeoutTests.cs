using System.Diagnostics;
using System.Net.Sockets;
using Metro.Notifications.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Metro.Notifications.Tests;

public class ResilienceAndTimeoutTests
{
    [Fact]
    [Trait("Requirement", "NFR-REL-01")]
    public async Task RabbitMqHealthCheck_WithDelayedProbeAndCancellationBudget_FailsFastWithin20s()
    {
        var probe = new SlowStubProbe(delay: TimeSpan.FromSeconds(30));
        var healthCheck = new RabbitMqHealthCheck(
            Options.Create(new NotificationRabbitMqOptions { Enabled = true, HostName = "rabbitmq", Port = 5672 }),
            probe);

        using var budgetCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(250));
        var sw = Stopwatch.StartNew();

        await Should.ThrowAsync<OperationCanceledException>(() =>
            healthCheck.CheckHealthAsync(new HealthCheckContext(), budgetCts.Token));

        sw.Stop();
        sw.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(20));
    }

    [Fact]
    [Trait("Requirement", "NFR-REL-01")]
    public async Task BoundedSmtpEmailSender_WhenEndpointRefusesConnection_FailsFastWithoutHanging()
    {
        // Bind ephemeral unused port so connection fails immediately without external DNS latency
        int closedPort;
        using (var listener = new TcpListener(System.Net.IPAddress.Loopback, 0))
        {
            listener.Start();
            closedPort = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        }

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Email:Host"] = "127.0.0.1",
                ["Email:Port"] = closedPort.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["Email:Email"] = "noreply@metroisjustabus.local"
            })
            .Build();

        var sender = new BoundedSmtpNotificationEmailSender(config, NullLogger<BoundedSmtpNotificationEmailSender>.Instance);
        var sw = Stopwatch.StartNew();

        await Should.ThrowAsync<Exception>(() =>
            sender.SendAsync("user@example.com", "Subject", "Body", "corr-rel-1"));

        sw.Stop();
        sw.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(20));
    }

    private sealed class SlowStubProbe : IRabbitMqHealthProbe
    {
        private readonly TimeSpan _delay;

        public SlowStubProbe(TimeSpan delay)
        {
            _delay = delay;
        }

        public Task CheckConnectivityAsync(NotificationRabbitMqOptions options, CancellationToken cancellationToken)
            => Task.Delay(_delay, cancellationToken);
    }
}
