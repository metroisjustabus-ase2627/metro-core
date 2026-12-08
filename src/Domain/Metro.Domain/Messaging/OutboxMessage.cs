using Metro.Shared.Entities;

namespace Metro.Domain.Messaging
{
    public class OutboxMessage : Entity
    {
        public Guid MessageId { get; private set; }
        public string EventType { get; private set; } = string.Empty;
        public string SchemaVersion { get; private set; } = string.Empty;
        public string CorrelationId { get; private set; } = string.Empty;
        public string PayloadJson { get; private set; } = string.Empty;
        public DateTime OccurredAtUtc { get; private set; }
        public DateTime? PublishedAtUtc { get; private set; }
        public int RetryCount { get; private set; }
        public string? LastError { get; private set; }

        private OutboxMessage()
        {
        }

        public OutboxMessage(
            Guid messageId,
            string eventType,
            string schemaVersion,
            string correlationId,
            string payloadJson,
            DateTime occurredAtUtc)
        {
            MessageId = messageId == Guid.Empty ? Guid.NewGuid() : messageId;
            EventType = eventType;
            SchemaVersion = schemaVersion;
            CorrelationId = string.IsNullOrWhiteSpace(correlationId) ? MessageId.ToString("N") : correlationId;
            PayloadJson = payloadJson;
            OccurredAtUtc = occurredAtUtc;
        }

        public void MarkPublished(DateTime publishedAtUtc)
        {
            PublishedAtUtc = publishedAtUtc;
            LastError = null;
        }

        public void RecordFailure(string error)
        {
            RetryCount++;
            LastError = error.Length > 1000 ? error[..1000] : error;
        }
    }
}
