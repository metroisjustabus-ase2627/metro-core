using Metro.Domain.Occupancy;
using Metro.Domain.Occupancy.Services;
using Metro.Domain.Tickets.Entities;
using Metro.Domain.Tickets.Enums;
using Shouldly;

namespace Metro.Domain.Tests.Tickets;

public class TicketAndOccupancyDomainTests
{
    [Fact]
    [Trait("Requirement", "FR-TKT-01")]
    [Trait("Requirement", "FR-TKT-06")]
    public void JourneyTicket_StartsValidityAtPurchase_AndTransitionsToExhaustedAndExpired()
    {
        var purchasedAt = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
        var type = new TicketType("2-Journey Pack", 3.50m, 1440, "Valid 24h", permittedJourneys: 2);
        var ticket = new Ticket(type, Guid.NewGuid(), "idem-1", purchasedAt);

        // Mutating type later does not alter issued ticket snapshot (TKT-D1)
        type.Update("Changed Name", 9.99m, 60, "Changed", 1);
        type.Withdraw();

        ticket.TypeNameSnapshot.ShouldBe("2-Journey Pack");
        ticket.PriceSnapshot.ShouldBe(3.50m);
        ticket.ValidFromUtc.ShouldBe(purchasedAt);
        ticket.ExpiresAtUtc.ShouldBe(purchasedAt.AddMinutes(1440));
        ticket.ResolveState(purchasedAt.AddHours(1)).ShouldBe(TicketState.Active);
        ticket.ResolveState(purchasedAt.AddMinutes(1441)).ShouldBe(TicketState.Expired);

        ticket.ConsumeJourney(purchasedAt.AddHours(1));
        ticket.RemainingJourneys.ShouldBe(1);
        ticket.ResolveState(purchasedAt.AddHours(1)).ShouldBe(TicketState.Active);

        ticket.ConsumeJourney(purchasedAt.AddHours(2));
        ticket.RemainingJourneys.ShouldBe(0);
        ticket.ResolveState(purchasedAt.AddHours(2)).ShouldBe(TicketState.Exhausted);
    }

    [Fact]
    [Trait("Requirement", "FR-TKT-06")]
    [Trait("Requirement", "FR-VAL-01")]
    public void UnlimitedTimePass_ActivatesOnFirstValidation_PerQ01()
    {
        var purchasedAt = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
        var firstUseAt = new DateTime(2026, 12, 5, 9, 30, 0, DateTimeKind.Utc);
        var passType = new TicketType("24h Pass", 7.00m, 1440, "Unlimited for 24h", permittedJourneys: null);

        var ticket = new Ticket(passType, Guid.NewGuid(), "pass-1", purchasedAt);
        ticket.ActivatedAtUtc.ShouldBeNull();
        ticket.ValidFromUtc.ShouldBeNull();
        ticket.ExpiresAtUtc.ShouldBeNull();
        ticket.ResolveState(purchasedAt.AddDays(3)).ShouldBe(TicketState.Active);

        ticket.ConsumeJourney(firstUseAt);
        ticket.ActivatedAtUtc.ShouldBe(firstUseAt);
        ticket.ValidFromUtc.ShouldBe(firstUseAt);
        ticket.ExpiresAtUtc.ShouldBe(firstUseAt.AddMinutes(1440));
        ticket.RemainingJourneys.ShouldBeNull();
        ticket.ResolveState(firstUseAt.AddHours(12)).ShouldBe(TicketState.Active);
        ticket.ResolveState(firstUseAt.AddMinutes(1441)).ShouldBe(TicketState.Expired);
    }

    [Theory]
    [Trait("Requirement", "FR-OCC-02")]
    [Trait("Requirement", "FR-OCC-03")]
    [InlineData(0, 50, OccupancyLevel.Low, 50)]
    [InlineData(24, 50, OccupancyLevel.Low, 26)]
    [InlineData(25, 50, OccupancyLevel.Medium, 25)]
    [InlineData(39, 50, OccupancyLevel.Medium, 11)]
    [InlineData(40, 50, OccupancyLevel.High, 10)]
    [InlineData(49, 50, OccupancyLevel.High, 1)]
    [InlineData(50, 50, OccupancyLevel.Full, 0)]
    [InlineData(65, 50, OccupancyLevel.Full, 0)]
    public void OccupancyLevelCalculator_ComputesLevelAndClampedAvailability(
        int occupancy,
        int capacity,
        OccupancyLevel expectedLevel,
        int expectedAvailable)
    {
        OccupancyLevelCalculator.Calculate(occupancy, capacity).ShouldBe(expectedLevel);
        OccupancyLevelCalculator.CalculateAvailableCapacity(capacity, occupancy).ShouldBe(expectedAvailable);
    }
}
