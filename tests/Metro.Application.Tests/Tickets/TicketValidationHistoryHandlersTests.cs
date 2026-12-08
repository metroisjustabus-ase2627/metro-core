using Metro.Application.Disruptions.Repositories;
using Metro.Application.History;
using Metro.Application.Network.Repositories;
using Metro.Application.Network.ViewModels;
using Metro.Application.Occupancy.Queries;
using Metro.Application.Results;
using Metro.Application.Tickets.Commands;
using Metro.Application.Tickets.Handlers;
using Metro.Application.Tickets.Queries;
using Metro.Application.Tickets.Repositories;
using Metro.Application.Tickets.ViewModels;
using Metro.Application.Validations.Commands;
using Metro.Application.Validations.Handlers;
using Metro.Domain.Tickets.Entities;
using Metro.Domain.Tickets.Repositories;
using Metro.Domain.Validations;
using Metro.Domain.Validations.Entities;
using Metro.Domain.Validations.Repositories;
using Metro.Shared.Data;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Metro.Application.Tests.Tickets;

public class TicketValidationHistoryHandlersTests
{
    private readonly IUnityOfWork _uow = Substitute.For<IUnityOfWork>();
    private readonly ITicketTypeRepository _ticketTypeRepo = Substitute.For<ITicketTypeRepository>();
    private readonly ITicketRepository _ticketRepo = Substitute.For<ITicketRepository>();
    private readonly ITicketQueryRepository _ticketQueryRepo = Substitute.For<ITicketQueryRepository>();
    private readonly IValidationRepository _validationRepo = Substitute.For<IValidationRepository>();
    private readonly INetworkQueryRepository _networkQueryRepo = Substitute.For<INetworkQueryRepository>();
    private readonly IDisruptionQueryRepository _disruptionQueryRepo = Substitute.For<IDisruptionQueryRepository>();

    [Fact]
    [Trait("Requirement", "FR-TKT-03")]
    [Trait("Requirement", "FR-TKT-04")]
    public async Task AcquireTicketHandler_ReturnsSameTicketOnSequentialAndConcurrentRetries()
    {
        var ownerId = Guid.NewGuid();
        var type = new TicketType("10-Pack", 12.00m, 43200, "Valid 30 days", 10);
        var existingDto = new TicketDto(
            Guid.NewGuid(), type.Id, type.Name, type.Price, type.ConditionsOfUse,
            type.ValidityDurationMinutes, type.PermittedJourneys, ownerId, "key-1",
            10, DateTime.UtcNow, DateTime.UtcNow, DateTime.UtcNow, DateTime.UtcNow.AddDays(30), "Active");

        // Sequential retry returns 200 OK with existing ticket
        _ticketQueryRepo.GetByIdempotencyKeyAsync(ownerId, "key-1", Arg.Any<CancellationToken>()).Returns(existingDto);
        var sut = new AcquireTicketHandler(_uow, _ticketTypeRepo, _ticketRepo, _ticketQueryRepo);

        var sequential = await sut.Handle(new AcquireTicketCommand
        {
            TicketTypeId = type.Id,
            OwnerUserId = ownerId,
            IdempotencyKey = "key-1"
        }, CancellationToken.None);

        sequential.Status.ShouldBe(ResultStatus.Ok);
        sequential.Data!.Id.ShouldBe(existingDto.Id);
        await _ticketRepo.DidNotReceive().CreateAsync(Arg.Any<Ticket>(), Arg.Any<CancellationToken>());

        // Concurrent duplicate hits SQLSTATE 23505 -> rolls back and returns 200 OK with winning ticket
        _ticketQueryRepo.GetByIdempotencyKeyAsync(ownerId, "key-race", Arg.Any<CancellationToken>())
            .Returns((TicketDto?)null, existingDto with { IdempotencyKey = "key-race" });
        _ticketTypeRepo.GetByIdAsync(type.Id, Arg.Any<CancellationToken>()).Returns(type);
        _uow.CommitAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception("race", new FakeSqlStateException("23505")));

        var concurrent = await sut.Handle(new AcquireTicketCommand
        {
            TicketTypeId = type.Id,
            OwnerUserId = ownerId,
            IdempotencyKey = "key-race"
        }, CancellationToken.None);

        concurrent.Status.ShouldBe(ResultStatus.Ok);
        concurrent.Data!.Id.ShouldBe(existingDto.Id);
        await _uow.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Requirement", "FR-ACC-03")]
    [Trait("Requirement", "FR-TKT-05")]
    public async Task GetTicketByIdHandler_EnforcesPassengerOwnership_403vs404()
    {
        var ownerId = Guid.NewGuid();
        var otherPassengerId = Guid.NewGuid();
        var ticketId = Guid.NewGuid();
        var dto = new TicketDto(
            ticketId, Guid.NewGuid(), "Single", 1.50m, "1 trip", 60, 1, ownerId, "k1",
            1, DateTime.UtcNow, DateTime.UtcNow, DateTime.UtcNow, DateTime.UtcNow.AddHours(1), "Active");

        _ticketQueryRepo.GetByIdAsync(ticketId, Arg.Any<CancellationToken>()).Returns(dto);
        var sut = new GetTicketByIdHandler(_ticketQueryRepo);

        var forbidden = await sut.Handle(new GetTicketByIdQuery
        {
            TicketId = ticketId,
            CallerUserId = otherPassengerId,
            IsStaff = false
        }, CancellationToken.None);
        forbidden.Status.ShouldBe(ResultStatus.Forbidden);

        var own = await sut.Handle(new GetTicketByIdQuery
        {
            TicketId = ticketId,
            CallerUserId = ownerId,
            IsStaff = false
        }, CancellationToken.None);
        own.Status.ShouldBe(ResultStatus.Ok);

        var missing = await sut.Handle(new GetTicketByIdQuery
        {
            TicketId = Guid.NewGuid(),
            CallerUserId = ownerId,
            IsStaff = false
        }, CancellationToken.None);
        missing.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    [Trait("Requirement", "FR-VAL-01")]
    [Trait("Requirement", "FR-VAL-02")]
    [Trait("Requirement", "FR-VAL-04")]
    [Trait("Requirement", "FR-OCC-01")]
    public async Task ValidateTicketHandler_ValidTicketAcceptedOnce_ConsumesOneJourney_AndIncrementsOccupancy()
    {
        var lineId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        var date = new DateOnly(2026, 12, 7);
        var now = new DateTime(2026, 12, 7, 9, 0, 0, DateTimeKind.Utc);
        var type = new TicketType("10-Journey", 10m, 43200, "Standard", 10);
        var ticket = new Ticket(type, Guid.NewGuid(), "idem-val", now.AddHours(-1));

        _validationRepo.FindAcceptedAsync(ticket.Id, tripId, date, Arg.Any<CancellationToken>())
            .Returns((ValidationRecord?)null);
        _ticketRepo.GetByIdAsync(ticket.Id, Arg.Any<CancellationToken>()).Returns(ticket);
        _networkQueryRepo.GetTripValidationContextAsync(tripId, date, Arg.Any<CancellationToken>())
            .Returns(new TripValidationContextDto(tripId, lineId, 50, true, [(Guid.NewGuid(), new TimeOnly(9, 0))]));
        _disruptionQueryRepo.IsTripCancelledAsync(lineId, tripId, date, Arg.Any<IReadOnlyList<(Guid, TimeOnly)>>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _validationRepo.IncrementTripOccupancyAsync(tripId, date, Arg.Any<CancellationToken>()).Returns(1);

        var sut = new ValidateTicketHandler(_uow, _validationRepo, _ticketRepo, _networkQueryRepo, _disruptionQueryRepo);
        var result = await sut.Handle(new ValidateTicketCommand
        {
            TicketId = ticket.Id,
            TripTemplateId = tripId,
            TripDate = date,
            TimestampUtc = now
        }, CancellationToken.None);

        result.Status.ShouldBe(ResultStatus.Ok);
        result.Data!.Accepted.ShouldBeTrue();
        result.Data.Duplicate.ShouldBeFalse();
        result.Data.RemainingJourneys.ShouldBe(9);
        result.Data.Occupancy.ShouldBe(1);
        await _validationRepo.Received(1).AddValidationAsync(Arg.Any<ValidationRecord>(), Arg.Any<CancellationToken>());
        await _validationRepo.Received(1).IncrementTripOccupancyAsync(tripId, date, Arg.Any<CancellationToken>());
    }

    [Theory]
    [Trait("Requirement", "FR-VAL-01")]
    [Trait("Requirement", "FR-VAL-03")]
    [InlineData("unknown_ticket")]
    [InlineData("trip_cancelled")]
    [InlineData("exhausted")]
    [InlineData("expired")]
    [InlineData("not_yet_valid")]
    public async Task ValidateTicketHandler_RejectionReasons_LogAttemptWithoutConsumingOrIncrementing(string scenario)
    {
        var lineId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        var date = new DateOnly(2026, 12, 7);
        var now = new DateTime(2026, 12, 7, 9, 0, 0, DateTimeKind.Utc);

        Ticket? ticket = null;
        var ticketId = Guid.NewGuid();

        if (scenario != ValidationReasonCodes.UnknownTicket)
        {
            var type = new TicketType("Single", 2m, 60, "Standard", 1);
            var purchasedAt = scenario switch
            {
                ValidationReasonCodes.Expired => now.AddHours(-3),
                ValidationReasonCodes.NotYetValid => now.AddHours(2),
                _ => now.AddMinutes(-10)
            };

            ticket = new Ticket(type, Guid.NewGuid(), $"k-{scenario}", purchasedAt);
            if (scenario == ValidationReasonCodes.Exhausted)
            {
                ticket.ConsumeJourney(purchasedAt.AddMinutes(1));
            }

            ticketId = ticket.Id;
        }

        _validationRepo.FindAcceptedAsync(ticketId, tripId, date, Arg.Any<CancellationToken>()).Returns((ValidationRecord?)null);
        _ticketRepo.GetByIdAsync(ticketId, Arg.Any<CancellationToken>()).Returns(ticket);
        _networkQueryRepo.GetTripValidationContextAsync(tripId, date, Arg.Any<CancellationToken>())
            .Returns(new TripValidationContextDto(tripId, lineId, 50, true, [(Guid.NewGuid(), new TimeOnly(9, 0))]));
        _disruptionQueryRepo.IsTripCancelledAsync(lineId, tripId, date, Arg.Any<IReadOnlyList<(Guid, TimeOnly)>>(), Arg.Any<CancellationToken>())
            .Returns(scenario == ValidationReasonCodes.TripCancelled);

        var sut = new ValidateTicketHandler(_uow, _validationRepo, _ticketRepo, _networkQueryRepo, _disruptionQueryRepo);
        var result = await sut.Handle(new ValidateTicketCommand
        {
            TicketId = ticketId,
            TripTemplateId = tripId,
            TripDate = date,
            TimestampUtc = now
        }, CancellationToken.None);

        result.Status.ShouldBe(ResultStatus.Ok);
        result.Data!.Accepted.ShouldBeFalse();
        result.Data.ReasonCode.ShouldBe(scenario);
        await _validationRepo.DidNotReceive().AddValidationAsync(Arg.Any<ValidationRecord>(), Arg.Any<CancellationToken>());
        await _validationRepo.DidNotReceive().IncrementTripOccupancyAsync(Arg.Any<Guid>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>());
        await _validationRepo.Received(1).AddAttemptLogAsync(
            Arg.Is<ValidationAttemptLog>(a => !a.Accepted && a.ReasonCode == scenario),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Requirement", "FR-OCC-02")]
    public async Task GetTripOccupancyForStaffHandler_ClampsAvailableCapacityAtZeroWhenOverCapacity()
    {
        var lineId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        var date = new DateOnly(2026, 12, 7);

        _networkQueryRepo.GetTripValidationContextAsync(tripId, date, Arg.Any<CancellationToken>())
            .Returns(new TripValidationContextDto(tripId, lineId, EffectiveCapacity: 40, true, []));
        _validationRepo.GetTripOccupancyCountAsync(tripId, date, Arg.Any<CancellationToken>()).Returns(45);

        var sut = new GetTripOccupancyForStaffHandler(_networkQueryRepo, _validationRepo);
        var result = await sut.Handle(new GetTripOccupancyForStaffQuery { TripTemplateId = tripId, Date = date }, CancellationToken.None);

        result.Status.ShouldBe(ResultStatus.Ok);
        result.Data!.Capacity.ShouldBe(40);
        result.Data.Occupancy.ShouldBe(45);
        result.Data.AvailableCapacity.ShouldBe(0);
        result.Data.Level.ShouldBe("Full");
    }

    [Fact]
    [Trait("Requirement", "FR-HIS-01")]
    [Trait("Requirement", "FR-HIS-02")]
    public void HistoryValidators_EnforceRangeAndPaginationGuardrails_PerHisD3()
    {
        var reportValidator = new GetValidationReportQueryValidator();
        reportValidator.Validate(new GetValidationReportQuery
        {
            From = new DateOnly(2026, 12, 10),
            To = new DateOnly(2026, 12, 1)
        }).IsValid.ShouldBeFalse();

        reportValidator.Validate(new GetValidationReportQuery
        {
            From = new DateOnly(2025, 1, 1),
            To = new DateOnly(2026, 6, 1)
        }).IsValid.ShouldBeFalse();

        var disruptionValidator = new GetDisruptionHistoryQueryValidator();
        disruptionValidator.Validate(new GetDisruptionHistoryQuery
        {
            From = new DateOnly(2026, 12, 1),
            To = new DateOnly(2026, 12, 7),
            Page = 1,
            PageSize = 101
        }).IsValid.ShouldBeFalse();
    }

    private sealed class FakeSqlStateException : Exception
    {
        public string SqlState { get; }

        public FakeSqlStateException(string sqlState) : base("unique violation")
        {
            SqlState = sqlState;
        }
    }
}
