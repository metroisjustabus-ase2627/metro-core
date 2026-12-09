using System.Text.Json;
using Metro.Messaging.Contracts;
using Metro.Notifications.Controllers;
using Metro.Notifications.Domain;
using Metro.Notifications.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Metro.Notifications.Tests;

public class NotificationEventProcessorTests
{
    private readonly InMemoryNotificationEventStore _store = new();
    private readonly INotificationEmailSender _emailSender = Substitute.For<INotificationEmailSender>();
    private readonly NotificationEventProcessor _sut;

    public NotificationEventProcessorTests()
    {
        _emailSender
            .SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _sut = new NotificationEventProcessor(_store, _emailSender, NullLogger<NotificationEventProcessor>.Instance);
    }

    [Fact]
    [Trait("Requirement", "FR-SUB-04")]
    [Trait("Requirement", "FR-SUB-06")]
    [Trait("Requirement", "NFR-REL-02")]
    public async Task DisruptionEvent_NotifiesOnlyAffectedSubscribers_DeduplicatesOverlaps_MarksEmailDispatched_AndIsIdempotent()
    {
        var lineL = Guid.NewGuid();
        var lineM = Guid.NewGuid();
        var stop1 = Guid.NewGuid();
        var trip1 = Guid.NewGuid();
        var passengerA = Guid.NewGuid();
        var passengerB = Guid.NewGuid();

        // Passenger A subscribed to BOTH line L and stop1 (overlapping subscriptions -> must get ONLY 1 notification)
        _store.Subscriptions.Add(new Subscription(passengerA, SubscriptionTargetType.Line, lineL, true, true, false, "a@example.com", DateTime.UtcNow));
        _store.Subscriptions.Add(new Subscription(passengerA, SubscriptionTargetType.Stop, stop1, true, true, false, "a@example.com", DateTime.UtcNow));
        // Passenger B subscribed to unrelated line M -> must receive 0 notifications
        _store.Subscriptions.Add(new Subscription(passengerB, SubscriptionTargetType.Line, lineM, true, true, false, "b@example.com", DateTime.UtcNow));

        var evt = new DisruptionChangedEventV1
        {
            MessageId = Guid.NewGuid(),
            OccurredAtUtc = DateTime.UtcNow,
            CorrelationId = "corr-sub-1",
            DisruptionId = Guid.NewGuid(),
            ChangeKind = "Created",
            DisruptionType = "Cancellation",
            Scope = "Line",
            LineId = lineL,
            StopIds = [stop1],
            TripTemplateIds = [trip1],
            StartsAtUtc = DateTime.UtcNow,
            EndsAtUtc = DateTime.UtcNow.AddHours(2),
            Summary = "Line L service suspended"
        };

        var first = await _sut.ProcessDisruptionEventAsync(evt);
        first.AlreadyProcessed.ShouldBeFalse();
        first.InAppNotificationsCreated.ShouldBe(1);
        first.EmailsAttempted.ShouldBe(1);
        first.EmailsSent.ShouldBe(1);
        _store.Notifications.Count.ShouldBe(1);
        _store.Notifications[0].OwnerUserId.ShouldBe(passengerA);
        _store.Notifications[0].EmailDispatched.ShouldBeTrue();

        // Redeliver exact same MessageId -> idempotent (0 new notifications, 0 extra emails)
        var duplicate = await _sut.ProcessDisruptionEventAsync(evt);
        duplicate.AlreadyProcessed.ShouldBeTrue();
        duplicate.InAppNotificationsCreated.ShouldBe(0);
        _store.Notifications.Count.ShouldBe(1);
        await _emailSender.Received(1).SendAsync("a@example.com", Arg.Any<string>(), Arg.Any<string>(), "corr-sub-1", Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Requirement", "FR-SUB-03")]
    [Trait("Requirement", "NFR-AV-01")]
    public async Task ChannelPreferencesAndSmtpFaultIsolation_WorkAsSpecified()
    {
        var lineL = Guid.NewGuid();
        var mutedUser = Guid.NewGuid();
        var inAppOnlyUser = Guid.NewGuid();
        var emailFailingUser = Guid.NewGuid();

        _store.Subscriptions.Add(new Subscription(mutedUser, SubscriptionTargetType.Line, lineL, true, true, isMuted: true, "muted@example.com", DateTime.UtcNow));
        _store.Subscriptions.Add(new Subscription(inAppOnlyUser, SubscriptionTargetType.Line, lineL, emailEnabled: false, inAppEnabled: true, isMuted: false, "inapp@example.com", DateTime.UtcNow));
        _store.Subscriptions.Add(new Subscription(emailFailingUser, SubscriptionTargetType.Line, lineL, emailEnabled: true, inAppEnabled: true, isMuted: false, "fail@example.com", DateTime.UtcNow));

        _emailSender.SendAsync("fail@example.com", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new TimeoutException("SMTP timed out after 5s"));

        var evt = new NetworkChangedEventV1
        {
            MessageId = Guid.NewGuid(),
            OccurredAtUtc = DateTime.UtcNow,
            CorrelationId = "corr-net-1",
            ChangeKind = "ScheduleUpdated",
            LineId = lineL,
            StopIds = [],
            TripTemplateIds = [],
            AffectedHorizonDays = 7,
            Summary = "Schedule updated"
        };

        var result = await _sut.ProcessNetworkEventAsync(evt);

        result.InAppNotificationsCreated.ShouldBe(2);
        result.EmailsAttempted.ShouldBe(1);
        result.EmailsSent.ShouldBe(0);
        _store.Notifications.Select(n => n.OwnerUserId).ShouldNotContain(mutedUser);
        _store.Notifications.Select(n => n.OwnerUserId).ShouldContain(inAppOnlyUser);
        _store.Notifications.Single(n => n.OwnerUserId == emailFailingUser).EmailDispatched.ShouldBeFalse();
    }

    [Fact]
    [Trait("Requirement", "FR-SUB-04")]
    public async Task DisruptionUpdateBelowFiveMinutes_IsSuppressedByQ03Policy()
    {
        var lineL = Guid.NewGuid();
        _store.Subscriptions.Add(new Subscription(Guid.NewGuid(), SubscriptionTargetType.Line, lineL, false, true, false, null, DateTime.UtcNow));

        var evt = new DisruptionChangedEventV1
        {
            MessageId = Guid.NewGuid(),
            OccurredAtUtc = DateTime.UtcNow,
            CorrelationId = "corr-q03",
            DisruptionId = Guid.NewGuid(),
            ChangeKind = "Updated",
            DisruptionType = "Delay",
            Scope = "Line",
            LineId = lineL,
            DelayMinutes = 12,
            DelayDeltaMinutes = 2,
            StartsAtUtc = DateTime.UtcNow,
            EndsAtUtc = DateTime.UtcNow.AddHours(1),
            Summary = "Minor delay tweak"
        };

        var result = await _sut.ProcessDisruptionEventAsync(evt);

        result.SuppressedByPolicy.ShouldBeTrue();
        result.InAppNotificationsCreated.ShouldBe(0);
        _store.Notifications.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Requirement", "FR-SUB-01")]
    [Trait("Requirement", "CON-ARC-04")]
    public void CreateSubscriptionRequest_AcceptsStringAndIntegerTargetTypes()
    {
        var webOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var id = Guid.NewGuid();

        var fromString = JsonSerializer.Deserialize<CreateSubscriptionRequest>(
            $$"""{"targetType":"Line","targetId":"{{id}}","inAppEnabled":true}""",
            webOptions);
        fromString.ShouldNotBeNull();
        fromString!.TargetType.ShouldBe(SubscriptionTargetType.Line);

        var fromInt = JsonSerializer.Deserialize<CreateSubscriptionRequest>(
            $$"""{"targetType":2,"targetId":"{{id}}","inAppEnabled":true}""",
            webOptions);
        fromInt.ShouldNotBeNull();
        fromInt!.TargetType.ShouldBe(SubscriptionTargetType.Stop);
    }

    private sealed class InMemoryNotificationEventStore : INotificationEventStore
    {
        public HashSet<Guid> ProcessedIds { get; } = [];
        public List<Subscription> Subscriptions { get; } = [];
        public List<InAppNotification> Notifications { get; } = [];

        public Task<bool> TryBeginProcessingAsync(Guid messageId, string eventType, string correlationId, CancellationToken cancellationToken = default)
            => Task.FromResult(ProcessedIds.Add(messageId));

        public Task<IReadOnlyList<Subscription>> FindMatchingUnmutedSubscriptionsAsync(
            Guid? lineId,
            IReadOnlyList<Guid> stopIds,
            IReadOnlyList<Guid> tripTemplateIds,
            CancellationToken cancellationToken = default)
        {
            var matched = Subscriptions.Where(s => !s.IsMuted && (
                (lineId.HasValue && s.TargetType == SubscriptionTargetType.Line && s.TargetId == lineId.Value)
                || (s.TargetType == SubscriptionTargetType.Stop && stopIds.Contains(s.TargetId))
                || (s.TargetType == SubscriptionTargetType.ScheduledTrip && tripTemplateIds.Contains(s.TargetId)))).ToList();
            return Task.FromResult<IReadOnlyList<Subscription>>(matched);
        }

        public Task PersistNotificationsAsync(IReadOnlyList<InAppNotification> notifications, CancellationToken cancellationToken = default)
        {
            Notifications.AddRange(notifications);
            return Task.CompletedTask;
        }

        public Task MarkEmailDispatchedAsync(Guid messageId, Guid ownerUserId, CancellationToken cancellationToken = default)
        {
            var notification = Notifications.FirstOrDefault(n => n.SourceMessageId == messageId && n.OwnerUserId == ownerUserId);
            notification?.MarkEmailDispatched();
            return Task.CompletedTask;
        }
    }
}
