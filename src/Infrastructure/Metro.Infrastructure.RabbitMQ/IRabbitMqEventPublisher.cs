using Metro.Domain.Messaging;

namespace Metro.Infrastructure.RabbitMQ
{
    public interface IRabbitMqEventPublisher
    {
        Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken = default);
    }
}
