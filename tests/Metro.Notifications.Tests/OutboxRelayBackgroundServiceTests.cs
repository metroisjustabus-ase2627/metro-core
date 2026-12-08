using Metro.Domain.Messaging;
using Metro.Infrastructure.RabbitMQ;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Metro.Notifications.Tests;

public class OutboxRelayBackgroundServiceTests
{
    [Fact]
    [Trait("Requirement", "NFR-AV-01")]
    [Trait("Requirement", "NFR-REL-03")]
    public async Task OutboxRelay_KeepsMessagesBufferedDuringBrokerOutage_AndPublishesAllTenAfterRecovery()
    {
        var messages = Enumerable.Range(1, 10)
            .Select(i => new OutboxMessage(
                Guid.NewGuid(),
                "disruption.changed.v1",
                "1.0",
                $"corr-{i}",
                $"{{\"seq\":{i}}}",
                DateTime.UtcNow.AddSeconds(i)))
            .ToList();

        var outboxRepo = Substitute.For<IOutboxRepository>();
        outboxRepo.GetUnpublishedBatchAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<IReadOnlyList<OutboxMessage>>(messages.Where(m => m.PublishedAtUtc == null).ToList()));

        var brokerUp = false;
        var publishedIds = new List<Guid>();
        var publisher = Substitute.For<IRabbitMqEventPublisher>();
        publisher.PublishAsync(Arg.Any<OutboxMessage>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                if (!brokerUp)
                {
                    throw new InvalidOperationException("Broker unavailable");
                }

                publishedIds.Add(ci.Arg<OutboxMessage>().MessageId);
                return Task.CompletedTask;
            });

        var services = new ServiceCollection();
        services.AddScoped(_ => outboxRepo);
        using var provider = services.BuildServiceProvider();

        var relay = new OutboxRelayBackgroundService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            publisher,
            Options.Create(new RabbitMqOptions { Enabled = true, HostName = "rabbitmq", BatchSize = 25 }),
            NullLogger<OutboxRelayBackgroundService>.Instance);

        // Outage phase: 0 published, all 10 buffered with RetryCount = 1, no unhandled exception
        var duringOutage = await relay.ProcessBatchAsync();
        duringOutage.ShouldBe(0);
        messages.All(m => m.PublishedAtUtc is null && m.RetryCount == 1).ShouldBeTrue();

        // Recovery phase: all 10 pending events published cleanly
        brokerUp = true;
        var afterRecovery = await relay.ProcessBatchAsync();
        afterRecovery.ShouldBe(10);
        publishedIds.Count.ShouldBe(10);
        messages.All(m => m.PublishedAtUtc is not null && m.LastError is null).ShouldBeTrue();
    }
}
