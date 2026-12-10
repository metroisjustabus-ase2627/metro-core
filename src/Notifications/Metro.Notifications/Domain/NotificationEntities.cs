using System.Text.Json.Serialization;

namespace Metro.Notifications.Domain
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum SubscriptionTargetType
    {
        Line = 1,
        Stop = 2,
        ScheduledTrip = 3
    }

    public sealed class Subscription
    {
        public Guid Id { get; private set; } = Guid.NewGuid();
        public Guid OwnerUserId { get; private set; }
        public SubscriptionTargetType TargetType { get; private set; }
        public Guid TargetId { get; private set; }
        public bool EmailEnabled { get; private set; }
        public bool InAppEnabled { get; private set; }
        public bool IsMuted { get; private set; }
        public string? SubscriberEmail { get; private set; }
        public DateTime CreatedAtUtc { get; private set; }

        private Subscription()
        {
        }

        public Subscription(
            Guid ownerUserId,
            SubscriptionTargetType targetType,
            Guid targetId,
            bool emailEnabled,
            bool inAppEnabled,
            bool isMuted,
            string? subscriberEmail,
            DateTime createdAtUtc)
        {
            OwnerUserId = ownerUserId;
            TargetType = targetType;
            TargetId = targetId;
            EmailEnabled = emailEnabled;
            InAppEnabled = inAppEnabled;
            IsMuted = isMuted;
            SubscriberEmail = string.IsNullOrWhiteSpace(subscriberEmail) ? null : subscriberEmail.Trim().ToLowerInvariant();
            CreatedAtUtc = createdAtUtc;
        }

        public void UpdatePreferences(bool emailEnabled, bool inAppEnabled, bool isMuted, string? subscriberEmail = null)
        {
            EmailEnabled = emailEnabled;
            InAppEnabled = inAppEnabled;
            IsMuted = isMuted;
            if (!string.IsNullOrWhiteSpace(subscriberEmail))
            {
                SubscriberEmail = subscriberEmail.Trim().ToLowerInvariant();
            }
        }
    }

    public sealed class InAppNotification
    {
        public Guid Id { get; private set; } = Guid.NewGuid();
        public Guid OwnerUserId { get; private set; }
        public Guid SourceMessageId { get; private set; }
        public string EventType { get; private set; } = string.Empty;
        public string CorrelationId { get; private set; } = string.Empty;
        public string Title { get; private set; } = string.Empty;
        public string Body { get; private set; } = string.Empty;
        public bool EmailDispatched { get; private set; }
        public DateTime CreatedAtUtc { get; private set; }
        public DateTime? ReadAtUtc { get; private set; }

        private InAppNotification()
        {
        }

        public InAppNotification(
            Guid ownerUserId,
            Guid sourceMessageId,
            string eventType,
            string correlationId,
            string title,
            string body,
            bool emailDispatched,
            DateTime createdAtUtc)
        {
            OwnerUserId = ownerUserId;
            SourceMessageId = sourceMessageId;
            EventType = eventType;
            CorrelationId = correlationId;
            Title = title;
            Body = body;
            EmailDispatched = emailDispatched;
            CreatedAtUtc = createdAtUtc;
        }

        public void MarkRead(DateTime readAtUtc)
        {
            ReadAtUtc ??= readAtUtc;
        }

        public void MarkEmailDispatched() => EmailDispatched = true;
    }

    public sealed class ProcessedMessage
    {
        public Guid MessageId { get; private set; }
        public string EventType { get; private set; } = string.Empty;
        public string CorrelationId { get; private set; } = string.Empty;
        public DateTime ProcessedAtUtc { get; private set; }

        private ProcessedMessage()
        {
        }

        public ProcessedMessage(Guid messageId, string eventType, string correlationId, DateTime processedAtUtc)
        {
            MessageId = messageId;
            EventType = eventType;
            CorrelationId = correlationId;
            ProcessedAtUtc = processedAtUtc;
        }
    }
}
