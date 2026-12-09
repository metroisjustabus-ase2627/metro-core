using System.Text.Json;
using Metro.Domain.Disruptions.Enums;
using Metro.Domain.Network.Entities;
using Metro.Domain.Network.Enums;
using Metro.Domain.Network.Services;
using Metro.Domain.Occupancy;
using Metro.Domain.Tickets.Enums;
using Shouldly;

namespace Metro.Domain.Tests.Network;

public class NetworkDomainTests
{
    [Theory]
    [Trait("Requirement", "FR-NET-02")]
    [InlineData(2026, 12, 7, ServiceDayType.Weekday)]   // Monday
    [InlineData(2026, 12, 11, ServiceDayType.Weekday)]  // Friday
    [InlineData(2026, 12, 12, ServiceDayType.Saturday)] // Saturday
    [InlineData(2026, 12, 13, ServiceDayType.Sunday)]   // Sunday
    public void ServiceDayResolver_MapsCalendarDatesCorrectly(int year, int month, int day, ServiceDayType expected)
    {
        var resolved = ServiceDayResolver.Resolve(new DateOnly(year, month, day));
        resolved.ShouldBe(expected);
    }

    [Fact]
    [Trait("Requirement", "FR-OPS-01")]
    [Trait("Requirement", "FR-OPS-03")]
    [Trait("Requirement", "FR-OCC-04")]
    public void Line_EnforcesMinimumTwoDistinctStops_AndPositiveDefaultCapacity()
    {
        var s1 = Guid.NewGuid();
        var s2 = Guid.NewGuid();

        Should.Throw<ArgumentException>(() => new Line("L1", "Blue Line", 50, [s1]));
        Should.Throw<ArgumentException>(() => new Line("L1", "Blue Line", 50, [s1, s1]));
        Should.Throw<ArgumentOutOfRangeException>(() => new Line("L1", "Blue Line", 0, [s1, s2]));

        var line = new Line(" l1 ", "Blue Line", 60, [s1, s2]);
        line.Code.ShouldBe("L1");
        line.DefaultCapacity.ShouldBe(60);
        line.Stops.Select(s => s.OrderIndex).ShouldBe([1, 2]);
        line.IsActive.ShouldBeTrue();

        line.Deactivate();
        line.IsActive.ShouldBeFalse();
    }

    [Fact]
    [Trait("Requirement", "FR-OPS-03")]
    [Trait("Requirement", "FR-OCC-04")]
    public void ScheduledTripTemplate_EnforcesStrictlyIncreasingTimes_AndCapacityOverridePrecedence()
    {
        var scheduleId = Guid.NewGuid();
        var lineId = Guid.NewGuid();
        var s1 = Guid.NewGuid();
        var s2 = Guid.NewGuid();
        var s3 = Guid.NewGuid();

        Should.Throw<ArgumentException>(() => new ScheduledTripTemplate(
            scheduleId,
            lineId,
            [(s1, new TimeOnly(8, 10)), (s2, new TimeOnly(8, 10))]));

        Should.Throw<ArgumentException>(() => new ScheduledTripTemplate(
            scheduleId,
            lineId,
            [(s1, new TimeOnly(8, 10)), (s2, new TimeOnly(8, 5))]));

        var trip = new ScheduledTripTemplate(
            scheduleId,
            lineId,
            [(s1, new TimeOnly(8, 0)), (s2, new TimeOnly(8, 15)), (s3, new TimeOnly(8, 30))],
            capacityOverride: null);

        trip.GetEffectiveCapacity(50).ShouldBe(50);

        trip.SetCapacityOverride(80);
        trip.GetEffectiveCapacity(50).ShouldBe(80);
        Should.Throw<ArgumentOutOfRangeException>(() => trip.SetCapacityOverride(0));
    }

    [Fact]
    [Trait("Requirement", "FR-HIS-03")]
    public void Schedule_ClosesEffectiveRangeForVersioning()
    {
        var schedule = new Schedule(Guid.NewGuid(), ServiceDayType.Weekday, new DateOnly(2026, 11, 1));
        schedule.IsActive.ShouldBeTrue();
        schedule.EffectiveTo.ShouldBeNull();

        schedule.CloseEffectiveRange(new DateOnly(2026, 11, 30));
        schedule.IsActive.ShouldBeFalse();
        schedule.EffectiveTo.ShouldBe(new DateOnly(2026, 11, 30));
    }

    [Fact]
    [Trait("Requirement", "CON-ARC-04")]
    public void DomainEnums_AcceptBothStringAndIntegerJsonValues()
    {
        var webOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        JsonSerializer.Deserialize<ServiceDayType>("\"Weekday\"", webOptions).ShouldBe(ServiceDayType.Weekday);
        JsonSerializer.Deserialize<ServiceDayType>("2", webOptions).ShouldBe(ServiceDayType.Saturday);

        JsonSerializer.Deserialize<DisruptionType>("\"Delay\"", webOptions).ShouldBe(DisruptionType.Delay);
        JsonSerializer.Deserialize<DisruptionType>("2", webOptions).ShouldBe(DisruptionType.Cancellation);

        JsonSerializer.Deserialize<DisruptionScope>("\"PeriodOnLine\"", webOptions).ShouldBe(DisruptionScope.PeriodOnLine);
        JsonSerializer.Deserialize<DisruptionScope>("3", webOptions).ShouldBe(DisruptionScope.Trip);

        JsonSerializer.Deserialize<TicketState>("\"Active\"", webOptions).ShouldBe(TicketState.Active);
        JsonSerializer.Deserialize<OccupancyLevel>("\"Full\"", webOptions).ShouldBe(OccupancyLevel.Full);
    }
}
