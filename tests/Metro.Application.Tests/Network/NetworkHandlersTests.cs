using Metro.Application.Disruptions.Repositories;
using Metro.Application.Network.Commands;
using Metro.Application.Network.Handlers;
using Metro.Application.Network.Queries;
using Metro.Application.Network.Repositories;
using Metro.Application.Network.Validators;
using Metro.Application.Network.ViewModels;
using Metro.Application.Results;
using Metro.Domain.Disruptions.Enums;
using Metro.Domain.Disruptions.Services;
using Metro.Domain.Messaging;
using Metro.Domain.Network.Entities;
using Metro.Domain.Network.Enums;
using Metro.Domain.Network.Repositories;
using Metro.Shared.Data;
using NSubstitute;
using Shouldly;

namespace Metro.Application.Tests.Network;

public class NetworkHandlersTests
{
    private readonly IUnityOfWork _uow = Substitute.For<IUnityOfWork>();
    private readonly IStopRepository _stopRepo = Substitute.For<IStopRepository>();
    private readonly ILineRepository _lineRepo = Substitute.For<ILineRepository>();
    private readonly IScheduleRepository _scheduleRepo = Substitute.For<IScheduleRepository>();
    private readonly IOutboxRepository _outboxRepo = Substitute.For<IOutboxRepository>();
    private readonly ICorrelationContext _correlation = Substitute.For<ICorrelationContext>();
    private readonly INetworkQueryRepository _networkQueryRepo = Substitute.For<INetworkQueryRepository>();
    private readonly IDisruptionQueryRepository _disruptionQueryRepo = Substitute.For<IDisruptionQueryRepository>();

    public NetworkHandlersTests()
    {
        _correlation.CorrelationId.Returns("corr-network-1");
    }

    [Fact]
    [Trait("Requirement", "FR-OPS-03")]
    public void Validators_RejectInvalidLineAndNonIncreasingStopTimes()
    {
        var lineValidator = new CreateLineCommandValidator();
        var badLine = lineValidator.Validate(new CreateLineCommand
        {
            Code = "L1",
            Name = "Blue",
            DefaultCapacity = 0,
            StopIds = [Guid.NewGuid()]
        });

        badLine.IsValid.ShouldBeFalse();
        badLine.Errors.ShouldContain(e => e.PropertyName == nameof(CreateLineCommand.DefaultCapacity));
        badLine.Errors.ShouldContain(e => e.PropertyName == nameof(CreateLineCommand.StopIds));

        var schedValidator = new UpsertScheduleCommandValidator();
        var badSched = schedValidator.Validate(new UpsertScheduleCommand
        {
            LineId = Guid.NewGuid(),
            ServiceDayType = ServiceDayType.Weekday,
            Trips =
            [
                new ScheduledTripInput
                {
                    StopTimes =
                    [
                        new TripStopTimeInput { StopId = Guid.NewGuid(), ExpectedTime = new TimeOnly(9, 0) },
                        new TripStopTimeInput { StopId = Guid.NewGuid(), ExpectedTime = new TimeOnly(8, 55) }
                    ]
                }
            ]
        });

        badSched.IsValid.ShouldBeFalse();
        badSched.Errors.ShouldContain(e => e.ErrorMessage.Contains("strictly increase"));
    }

    [Fact]
    [Trait("Requirement", "FR-OPS-01")]
    public async Task CreateLineHandler_WhenStopInactiveOrMissing_ReturnsBadRequest()
    {
        var s1 = new Stop("S1", "Central", isActive: true);
        var s2 = new Stop("S2", "Hospital", isActive: false);
        _lineRepo.GetByCodeAsync("L1", Arg.Any<CancellationToken>()).Returns((Line?)null);
        _stopRepo.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>()).Returns([s1, s2]);

        var sut = new CreateLineHandler(_uow, _lineRepo, _stopRepo);
        var result = await sut.Handle(new CreateLineCommand
        {
            Code = "L1",
            Name = "Blue Line",
            DefaultCapacity = 50,
            StopIds = [s1.Id, s2.Id]
        }, CancellationToken.None);

        result.Status.ShouldBe(ResultStatus.BadRequest);
        await _lineRepo.DidNotReceive().CreateAsync(Arg.Any<Line>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Requirement", "FR-OPS-02")]
    [Trait("Requirement", "FR-OPS-04")]
    [Trait("Requirement", "FR-HIS-03")]
    public async Task UpsertScheduleHandler_VersionsPreviousSchedule_AndWritesNetworkChangedOutboxEvent()
    {
        var s1 = Guid.NewGuid();
        var s2 = Guid.NewGuid();
        var line = new Line("L1", "Blue Line", 50, [s1, s2]);
        var previousSchedule = new Schedule(line.Id, ServiceDayType.Weekday, new DateOnly(2026, 11, 1));

        _lineRepo.GetByIdWithStopsAsync(line.Id, Arg.Any<CancellationToken>()).Returns(line);
        _scheduleRepo.GetCurrentActiveAsync(line.Id, ServiceDayType.Weekday, Arg.Any<CancellationToken>())
            .Returns(previousSchedule);

        OutboxMessage? capturedOutbox = null;
        _outboxRepo
            .When(x => x.AddAsync(Arg.Any<OutboxMessage>(), Arg.Any<CancellationToken>()))
            .Do(ci => capturedOutbox = ci.Arg<OutboxMessage>());

        var sut = new UpsertScheduleHandler(_uow, _lineRepo, _scheduleRepo, _outboxRepo, _correlation);
        var result = await sut.Handle(new UpsertScheduleCommand
        {
            LineId = line.Id,
            ServiceDayType = ServiceDayType.Weekday,
            EffectiveFrom = new DateOnly(2026, 12, 7),
            Trips =
            [
                new ScheduledTripInput
                {
                    StopTimes =
                    [
                        new TripStopTimeInput { StopId = s1, ExpectedTime = new TimeOnly(8, 0) },
                        new TripStopTimeInput { StopId = s2, ExpectedTime = new TimeOnly(8, 20) }
                    ]
                }
            ]
        }, CancellationToken.None);

        result.Status.ShouldBe(ResultStatus.Created);
        previousSchedule.EffectiveTo.ShouldBe(new DateOnly(2026, 12, 6));
        previousSchedule.IsActive.ShouldBeFalse();
        capturedOutbox.ShouldNotBeNull();
        capturedOutbox!.EventType.ShouldBe("network.changed.v1");
        capturedOutbox.CorrelationId.ShouldBe("corr-network-1");
        capturedOutbox.PayloadJson.ShouldContain("\"affectedHorizonDays\":7");
        await _uow.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Requirement", "FR-NET-02")]
    [Trait("Requirement", "FR-NET-04")]
    [Trait("Requirement", "FR-OCC-03")]
    public async Task GetLineTripsByDateHandler_AppliesDisruptionDelayAndPassengerOccupancyLevel()
    {
        var lineId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        var s1 = Guid.NewGuid();
        var s2 = Guid.NewGuid();
        var date = new DateOnly(2026, 12, 7);

        _networkQueryRepo.GetActiveLineAsync(lineId, Arg.Any<CancellationToken>())
            .Returns(new LineDto(lineId, "L1", "Blue", 50, true, []));

        _networkQueryRepo.GetLineTripsForDateAsync(lineId, ServiceDayType.Weekday, date, Arg.Any<CancellationToken>())
            .Returns(
            [
                new TripReadModel(
                    tripId,
                    lineId,
                    "L1",
                    "Blue",
                    EffectiveCapacity: 50,
                    CurrentOccupancy: 42,
                    StopTimes:
                    [
                        new TripStopReadModel(s1, "S1", "Central", 1, new TimeOnly(9, 0)),
                        new TripStopReadModel(s2, "S2", "Hospital", 2, new TimeOnly(9, 15))
                    ])
            ]);

        _disruptionQueryRepo.GetActiveSnapshotsAsync(Arg.Any<CancellationToken>())
            .Returns(
            [
                new ActiveDisruptionSnapshot(
                    Guid.NewGuid(),
                    DisruptionType.Delay,
                    DisruptionScope.Line,
                    lineId,
                    null,
                    null,
                    new DateTime(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc),
                    new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc),
                    10,
                    "Heavy traffic",
                    [])
            ]);

        var sut = new GetLineTripsByDateHandler(_networkQueryRepo, _disruptionQueryRepo);
        var result = await sut.Handle(new GetLineTripsByDateQuery { LineId = lineId, Date = date }, CancellationToken.None);

        result.Status.ShouldBe(ResultStatus.Ok);
        result.Data.ShouldNotBeNull();
        result.Data!.Count.ShouldBe(1);
        var trip = result.Data[0];
        trip.EffectiveDelayMinutes.ShouldBe(10);
        trip.OccupancyLevel.ShouldBe("High");
        trip.StopTimes[0].ScheduledTime.ShouldBe(new TimeOnly(9, 0));
        trip.StopTimes[0].ExpectedTime.ShouldBe(new TimeOnly(9, 10));
        trip.StopTimes[1].ExpectedTime.ShouldBe(new TimeOnly(9, 25));
    }
}
