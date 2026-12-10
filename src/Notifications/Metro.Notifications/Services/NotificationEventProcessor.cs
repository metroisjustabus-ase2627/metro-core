using System.Text.Json;
using Metro.Messaging.Contracts;
using Metro.Notifications.Data;
using Metro.Notifications.Domain;
using Microsoft.EntityFrameworkCore;

namespace Metro.Notifications.Services
{
    public interface INotificationEmailSender
    {
        Task<bool> SendAsync(string toEmail, string subject, string body, string correlationId, CancellationToken cancellationToken = default);
    }

    public sealed record NotificationProcessingResult(
        bool AlreadyProcessed,
        bool SuppressedByPolicy,
        int InAppNotificationsCreated,
        int EmailsAttempted,
        int EmailsSent = 0);

    public interface INotificationEventStore
    {
        Task<bool> TryBeginProcessingAsync(Guid messageId, string eventType, string correlationId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<Subscription>> FindMatchingUnmutedSubscriptionsAsync(
            Guid? lineId,
            IReadOnlyList<Guid> stopIds,
            IReadOnlyList<Guid> tripTemplateIds,
            CancellationToken cancellationToken = default);
        Task PersistNotificationsAsync(IReadOnlyList<InAppNotification> notifications, CancellationToken cancellationToken = default);
        Task MarkEmailDispatchedAsync(Guid messageId, Guid ownerUserId, CancellationToken cancellationToken = default);
    }

    public sealed class EfNotificationEventStore : INotificationEventStore
    {
        private readonly NotificationsDbContext _db;

        public EfNotificationEventStore(NotificationsDbContext db)
        {
            _db = db;
        }

        public async Task<bool> TryBeginProcessingAsync(
            Guid messageId,
            string eventType,
            string correlationId,
            CancellationToken cancellationToken = default)
        {
            var exists = await _db.ProcessedMessages.AnyAsync(x => x.MessageId == messageId, cancellationToken);
            if (exists)
            {
                return false;
            }

            _db.ProcessedMessages.Add(new ProcessedMessage(messageId, eventType, correlationId, DateTime.UtcNow));
            try
            {
                await _db.SaveChangesAsync(cancellationToken);
                return true;
            }
            catch (DbUpdateException)
            {
                _db.ChangeTracker.Clear();
                return false;
            }
        }

        public async Task<IReadOnlyList<Subscription>> FindMatchingUnmutedSubscriptionsAsync(
            Guid? lineId,
            IReadOnlyList<Guid> stopIds,
            IReadOnlyList<Guid> tripTemplateIds,
            CancellationToken cancellationToken = default)
        {
            var stopSet = stopIds.Distinct().ToList();
            var tripSet = tripTemplateIds.Distinct().ToList();

            return await _db.Subscriptions
                .AsNoTracking()
                .Where(s => !s.IsMuted && (
                    (lineId.HasValue && s.TargetType == SubscriptionTargetType.Line && s.TargetId == lineId.Value)
                    || (stopSet.Count > 0 && s.TargetType == SubscriptionTargetType.Stop && stopSet.Contains(s.TargetId))
                    || (tripSet.Count > 0 && s.TargetType == SubscriptionTargetType.ScheduledTrip && tripSet.Contains(s.TargetId))))
                .ToListAsync(cancellationToken);
        }

        public async Task PersistNotificationsAsync(
            IReadOnlyList<InAppNotification> notifications,
            CancellationToken cancellationToken = default)
        {
            if (notifications.Count == 0)
            {
                return;
            }

            foreach (var notification in notifications)
            {
                var duplicate = await _db.InAppNotifications.AnyAsync(
                    x => x.SourceMessageId == notification.SourceMessageId && x.OwnerUserId == notification.OwnerUserId,
                    cancellationToken);

                if (!duplicate)
                {
                    _db.InAppNotifications.Add(notification);
                }
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task MarkEmailDispatchedAsync(
            Guid messageId,
            Guid ownerUserId,
            CancellationToken cancellationToken = default)
        {
            var existing = await _db.InAppNotifications.FirstOrDefaultAsync(
                x => x.SourceMessageId == messageId && x.OwnerUserId == ownerUserId,
                cancellationToken);

            if (existing is null)
            {
                return;
            }

            existing.MarkEmailDispatched();
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    public sealed class NotificationEventProcessor
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private readonly INotificationEventStore _store;
        private readonly INotificationEmailSender _emailSender;
        private readonly ILogger<NotificationEventProcessor> _logger;

        public NotificationEventProcessor(
            INotificationEventStore store,
            INotificationEmailSender emailSender,
            ILogger<NotificationEventProcessor> logger)
        {
            _store = store;
            _emailSender = emailSender;
            _logger = logger;
        }

        public async Task<NotificationProcessingResult> ProcessAsync(
            string eventType,
            string payloadJson,
            CancellationToken cancellationToken = default)
        {
            if (string.Equals(eventType, EventTypes.DisruptionChangedV1, StringComparison.OrdinalIgnoreCase))
            {
                var evt = JsonSerializer.Deserialize<DisruptionChangedEventV1>(payloadJson, JsonOptions)
                    ?? throw new InvalidDataException("Invalid DisruptionChangedEventV1 payload.");
                return await ProcessDisruptionEventAsync(evt, cancellationToken);
            }

            if (string.Equals(eventType, EventTypes.NetworkChangedV1, StringComparison.OrdinalIgnoreCase))
            {
                var evt = JsonSerializer.Deserialize<NetworkChangedEventV1>(payloadJson, JsonOptions)
                    ?? throw new InvalidDataException("Invalid NetworkChangedEventV1 payload.");
                return await ProcessNetworkEventAsync(evt, cancellationToken);
            }

            throw new InvalidDataException($"Unsupported event type '{eventType}'.");
        }

        public async Task<NotificationProcessingResult> ProcessDisruptionEventAsync(
            DisruptionChangedEventV1 evt,
            CancellationToken cancellationToken = default)
        {
            // Q-03 (accepted 2026-12-03): notify on Created, Closed, or Updated with >= 5 min delay change.
            if (string.Equals(evt.ChangeKind, "Updated", StringComparison.OrdinalIgnoreCase)
                && evt.DelayDeltaMinutes.HasValue
                && Math.Abs(evt.DelayDeltaMinutes.Value) < 5)
            {
                await _store.TryBeginProcessingAsync(evt.MessageId, EventTypes.DisruptionChangedV1, evt.CorrelationId, cancellationToken);
                return new NotificationProcessingResult(false, true, 0, 0);
            }

            var claimed = await _store.TryBeginProcessingAsync(
                evt.MessageId,
                EventTypes.DisruptionChangedV1,
                evt.CorrelationId,
                cancellationToken);

            if (!claimed)
            {
                return new NotificationProcessingResult(true, false, 0, 0);
            }

            var title = $"Service {evt.DisruptionType} ({evt.ChangeKind})";
            var body = evt.DelayMinutes.HasValue
                ? $"{evt.Summary} (Delay: {evt.DelayMinutes} min)"
                : evt.Summary;

            return await FanOutAsync(
                evt.MessageId,
                EventTypes.DisruptionChangedV1,
                evt.CorrelationId,
                evt.LineId,
                evt.StopIds,
                evt.TripTemplateIds,
                title,
                body,
                cancellationToken);
        }

        public async Task<NotificationProcessingResult> ProcessNetworkEventAsync(
            NetworkChangedEventV1 evt,
            CancellationToken cancellationToken = default)
        {
            var claimed = await _store.TryBeginProcessingAsync(
                evt.MessageId,
                EventTypes.NetworkChangedV1,
                evt.CorrelationId,
                cancellationToken);

            if (!claimed)
            {
                return new NotificationProcessingResult(true, false, 0, 0);
            }

            var title = $"Network Update ({evt.ChangeKind})";
            var body = $"{evt.Summary} (Horizon: next {evt.AffectedHorizonDays} days)";

            return await FanOutAsync(
                evt.MessageId,
                EventTypes.NetworkChangedV1,
                evt.CorrelationId,
                evt.LineId,
                evt.StopIds,
                evt.TripTemplateIds,
                title,
                body,
                cancellationToken);
        }

        private async Task<NotificationProcessingResult> FanOutAsync(
            Guid messageId,
            string eventType,
            string correlationId,
            Guid? lineId,
            IReadOnlyList<Guid> stopIds,
            IReadOnlyList<Guid> tripTemplateIds,
            string title,
            string body,
            CancellationToken cancellationToken)
        {
            var matches = await _store.FindMatchingUnmutedSubscriptionsAsync(lineId, stopIds, tripTemplateIds, cancellationToken);
            if (matches.Count == 0)
            {
                return new NotificationProcessingResult(false, false, 0, 0);
            }

            // FR-SUB-04 & FR-SUB-06: deduplicate overlapping subscriptions per passenger.
            var perPassenger = matches
                .GroupBy(s => s.OwnerUserId)
                .Select(g => new
                {
                    OwnerUserId = g.Key,
                    InAppEnabled = g.Any(x => x.InAppEnabled),
                    EmailEnabled = g.Any(x => x.EmailEnabled),
                    Email = g.Select(x => x.SubscriberEmail).FirstOrDefault(e => !string.IsNullOrWhiteSpace(e))
                })
                .ToList();

            var now = DateTime.UtcNow;
            var toPersist = new List<InAppNotification>();

            foreach (var recipient in perPassenger)
            {
                if (recipient.InAppEnabled)
                {
                    toPersist.Add(new InAppNotification(
                        recipient.OwnerUserId,
                        messageId,
                        eventType,
                        correlationId,
                        title,
                        body,
                        emailDispatched: false,
                        now));
                }
            }

            await _store.PersistNotificationsAsync(toPersist, cancellationToken);

            var emailsAttempted = 0;
            var emailsSent = 0;
            foreach (var recipient in perPassenger.Where(r => r.EmailEnabled && !string.IsNullOrWhiteSpace(r.Email)))
            {
                emailsAttempted++;
                try
                {
                    var sent = await _emailSender.SendAsync(recipient.Email!, title, body, correlationId, cancellationToken);
                    if (sent)
                    {
                        emailsSent++;
                        if (recipient.InAppEnabled)
                        {
                            await _store.MarkEmailDispatchedAsync(messageId, recipient.OwnerUserId, cancellationToken);
                        }
                    }
                }
                catch (Exception ex)
                {
                    // NFR-AV-01 / NFR-REL-01: email failures do not roll back already-persisted InAppNotifications.
                    _logger.LogWarning(
                        ex,
                        "Failed to dispatch notification email for message {MessageId} [CorrelationId={CorrelationId}].",
                        messageId,
                        correlationId);
                }
            }

            return new NotificationProcessingResult(false, false, toPersist.Count, emailsAttempted, emailsSent);
        }
    }
}
