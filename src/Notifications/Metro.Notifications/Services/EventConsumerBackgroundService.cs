using System.Text;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Metro.Notifications.Services
{
    public sealed class NotificationRabbitMqOptions
    {
        public const string SectionName = "RabbitMQ";

        public bool Enabled { get; set; } = true;
        public string HostName { get; set; } = string.Empty;
        public int Port { get; set; } = 5672;
        public string UserName { get; set; } = "guest";
        public string Password { get; set; } = "guest";
        public string VirtualHost { get; set; } = "/";
        public string ExchangeName { get; set; } = "metro.events";
        public string QueueName { get; set; } = "notifications.events";
        public string DeadLetterExchange { get; set; } = "notifications.dlx";
        public string DeadLetterQueue { get; set; } = "notifications.dlq";
    }

    public sealed class EventConsumerBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly NotificationRabbitMqOptions _options;
        private readonly ILogger<EventConsumerBackgroundService> _logger;

        public EventConsumerBackgroundService(
            IServiceScopeFactory scopeFactory,
            Microsoft.Extensions.Options.IOptions<NotificationRabbitMqOptions> options,
            ILogger<EventConsumerBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _options = options.Value;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_options.Enabled || string.IsNullOrWhiteSpace(_options.HostName))
            {
                _logger.LogInformation("RabbitMQ consumer is in standby mode because RabbitMQ:HostName is not configured.");
                return;
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ConsumeLoopAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "RabbitMQ consumer connection lost; reconnecting in 5 seconds.");
                    try
                    {
                        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }
        }

        private async Task ConsumeLoopAsync(CancellationToken stoppingToken)
        {
            var factory = new ConnectionFactory
            {
                HostName = _options.HostName,
                Port = _options.Port,
                UserName = _options.UserName,
                Password = _options.Password,
                VirtualHost = _options.VirtualHost,
                RequestedConnectionTimeout = TimeSpan.FromSeconds(5)
            };

            await using var connection = await factory.CreateConnectionAsync(stoppingToken);
            await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

            await channel.ExchangeDeclareAsync(_options.ExchangeName, ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: stoppingToken);
            await channel.ExchangeDeclareAsync(_options.DeadLetterExchange, ExchangeType.Fanout, durable: true, autoDelete: false, cancellationToken: stoppingToken);
            await channel.QueueDeclareAsync(_options.DeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);
            await channel.QueueBindAsync(_options.DeadLetterQueue, _options.DeadLetterExchange, routingKey: string.Empty, cancellationToken: stoppingToken);

            var queueArgs = new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = _options.DeadLetterExchange
            };

            await channel.QueueDeclareAsync(_options.QueueName, durable: true, exclusive: false, autoDelete: false, arguments: queueArgs, cancellationToken: stoppingToken);
            await channel.QueueBindAsync(_options.QueueName, _options.ExchangeName, routingKey: "#", cancellationToken: stoppingToken);
            await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 10, global: false, cancellationToken: stoppingToken);

            var consumer = new AsyncEventingBasicConsumer(channel);
            consumer.ReceivedAsync += async (_, ea) =>
            {
                var eventType = ea.BasicProperties.Type ?? ea.RoutingKey;
                var correlationId = ea.BasicProperties.CorrelationId ?? Guid.NewGuid().ToString("N");
                var payload = Encoding.UTF8.GetString(ea.Body.ToArray());

                using (_logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
                {
                    try
                    {
                        using var scope = _scopeFactory.CreateScope();
                        var processor = scope.ServiceProvider.GetRequiredService<NotificationEventProcessor>();
                        await processor.ProcessAsync(eventType, payload, stoppingToken);
                        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, stoppingToken);
                    }
                    catch (InvalidDataException ex)
                    {
                        _logger.LogError(ex, "Poison message rejected to DLQ ({EventType}).", eventType);
                        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, stoppingToken);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Transient error processing message ({EventType}); requeuing.", eventType);
                        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, stoppingToken);
                    }
                }
            };

            await channel.BasicConsumeAsync(_options.QueueName, autoAck: false, consumer: consumer, cancellationToken: stoppingToken);
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
    }
}
