using Metro.Domain.Disruptions.Entities;
using Metro.Domain.Disruptions.Enums;
using Metro.Domain.Disruptions.Services;
using Shouldly;

namespace Metro.Domain.Tests.Disruptions;

public class DisruptionOverlayServiceTests
{
    [Fact]
    [Trait("Requirement", "FR-DIS-01")]
    [Trait("Requirement", "FR-DIS-02")]
    [Trait("Requirement", "FR-DIS-03")]
    public void Disruption_EnforcesDelayAndScopeInvariants_AndIdempotentClose()
    {
        var lineId = Guid.NewGuid();
        var start = new DateTime(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc);
        var end = start.AddHours(2);

        Should.Throw<ArgumentException>(() => new Disruption(
            DisruptionType.Delay, DisruptionScope.Line, lineId, null, null, start, end, null, "Delayed", null, start));

        Should.Throw<ArgumentException>(() => new Disruption(
            DisruptionType.Cancellation, DisruptionScope.Line, lineId, null, null, start, end, 10, "Cancelled", null, start));

        var disruption = new Disruption(
            DisruptionType.Delay, DisruptionScope.Line, lineId, null, null, start, end, 10, "Traffic jam", null, start);

        disruption.Close(end).ShouldBeTrue();
        disruption.Status.ShouldBe(DisruptionStatus.Closed);
        disruption.Close(end.AddMinutes(1)).ShouldBeFalse();
    }

    [Fact]
    [Trait("Requirement", "FR-NET-04")]
    [Trait("Requirement", "FR-DIS-03")]
    public void ComputeOverlay_AppliesDelayPrecedence_TripOverStopOverLine_AndMarksSkippedStops()
    {
        var lineId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        var s1 = Guid.NewGuid();
        var s2 = Guid.NewGuid();
        var s3 = Guid.NewGuid();
        var date = new DateOnly(2026, 12, 7);

        var stopTimes = new List<(Guid, TimeOnly)>
        {
            (s1, new TimeOnly(9, 0)),
            (s2, new TimeOnly(9, 15)),
            (s3, new TimeOnly(9, 30))
        };

        var windowStart = new DateTime(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc);
        var windowEnd = new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

        var disruptions = new List<ActiveDisruptionSnapshot>
        {
            new(Guid.NewGuid(), DisruptionType.Delay, DisruptionScope.Line, lineId, null, null, windowStart, windowEnd, 20, "Line delay", []),
            new(Guid.NewGuid(), DisruptionType.Delay, DisruptionScope.Stop, null, null, null, windowStart, windowEnd, 15, "Stop delay", [s2]),
            new(Guid.NewGuid(), DisruptionType.Delay, DisruptionScope.Trip, lineId, tripId, date, windowStart, windowEnd, 10, "Trip delay", []),
            new(Guid.NewGuid(), DisruptionType.Diversion, DisruptionScope.Line, lineId, null, null, windowStart, windowEnd, null, "Roadworks", [s2])
        };

        var overlay = DisruptionOverlayService.ComputeOverlay(lineId, tripId, date, stopTimes, disruptions);

        overlay.IsCancelled.ShouldBeFalse();
        // DIS-D2: Trip scope (10 min) beats Stop (15 min) and Line (20 min)
        overlay.EffectiveDelayMinutes.ShouldBe(10);
        overlay.SkippedStopIds.ShouldContain(s2);
        overlay.SkippedStopIds.ShouldNotContain(s1);
        DisruptionOverlayService.ApplyDelay(new TimeOnly(9, 0), overlay.EffectiveDelayMinutes)
            .ShouldBe(new TimeOnly(9, 10));
    }

    [Fact]
    [Trait("Requirement", "FR-NET-04")]
    public void ComputeOverlay_SameScopeTie_PicksLargestDelay_AndMarksCancellation()
    {
        var lineId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        var s1 = Guid.NewGuid();
        var s2 = Guid.NewGuid();
        var date = new DateOnly(2026, 12, 7);
        var stopTimes = new List<(Guid, TimeOnly)>
        {
            (s1, new TimeOnly(10, 0)),
            (s2, new TimeOnly(10, 20))
        };

        var start = new DateTime(2026, 12, 7, 9, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

        var disruptions = new List<ActiveDisruptionSnapshot>
        {
            new(Guid.NewGuid(), DisruptionType.Delay, DisruptionScope.Line, lineId, null, null, start, end, 7, "Minor delay", []),
            new(Guid.NewGuid(), DisruptionType.Delay, DisruptionScope.Line, lineId, null, null, start, end, 14, "Heavy delay", []),
            new(Guid.NewGuid(), DisruptionType.Cancellation, DisruptionScope.Trip, lineId, tripId, date, start, end, null, "Vehicle breakdown", [])
        };

        var overlay = DisruptionOverlayService.ComputeOverlay(lineId, tripId, date, stopTimes, disruptions);

        overlay.IsCancelled.ShouldBeTrue();
        overlay.EffectiveDelayMinutes.ShouldBe(14);
    }
}
