using Metro.Domain.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Metro.Infrastructure.RabbitMQ
{
    public sealed class OutboxRelayBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IRabbitMqEventPublisher _publisher;
        private readonly RabbitMqOptions _options;
        private readonly ILogger<OutboxRelayBackgroundService> _logger;

        public OutboxRelayBackgroundService(
            IServiceScopeFactory scopeFactory,
            IRabbitMqEventPublisher publisher,
            IOptions<RabbitMqOptions> options,
            ILogger<OutboxRelayBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _publisher = publisher;
            _options = options.Value;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_options.Enabled || string.IsNullOrWhiteSpace(_options.HostName))
            {
                _logger.LogInformation("RabbitMQ outbox relay is in standby mode because RabbitMQ:HostName is not configured.");
                return;
            }

            var interval = TimeSpan.FromSeconds(Math.Max(1, _options.PollIntervalSeconds));

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ProcessBatchAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Outbox relay iteration failed; will retry on next poll without blocking API traffic.");
                }

                try
                {
                    await Task.Delay(interval, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        public async Task<int> ProcessBatchAsync(CancellationToken cancellationToken = default)
        {
            using var scope = _scopeFactory.CreateScope();
            var outboxRepository = scope.ServiceProvider.GetRequiredService<IOutboxRepository>();

            var batch = await outboxRepository.GetUnpublishedBatchAsync(
                Math.Max(1, _options.BatchSize),
                cancellationToken);

            if (batch.Count == 0)
            {
                return 0;
            }

            var publishedCount = 0;
            foreach (var message in batch)
            {
                try
                {
                    await _publisher.PublishAsync(message, cancellationToken);
                    message.MarkPublished(DateTime.UtcNow);
                    publishedCount++;
                }
                catch (Exception ex)
                {
                    message.RecordFailure(ex.Message);
                    _logger.LogWarning(
                        ex,
                        "Failed to publish outbox message {MessageId} ({EventType}) [CorrelationId={CorrelationId}].",
                        message.MessageId,
                        message.EventType,
                        message.CorrelationId);
                }
            }

            await outboxRepository.SaveChangesAsync(cancellationToken);
            return publishedCount;
        }
    }
}
