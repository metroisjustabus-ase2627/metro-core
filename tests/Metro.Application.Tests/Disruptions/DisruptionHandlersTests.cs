using System.Text.Json;
using Metro.Application.Disruptions.Commands;
using Metro.Application.Disruptions.Handlers;
using Metro.Application.Results;
using Metro.Domain.Disruptions.Entities;
using Metro.Domain.Disruptions.Enums;
using Metro.Domain.Disruptions.Repositories;
using Metro.Domain.Messaging;
using Metro.Domain.Network.Entities;
using Metro.Domain.Network.Repositories;
using Metro.Shared.Data;
using NSubstitute;
using Shouldly;

namespace Metro.Application.Tests.Disruptions;

public class DisruptionHandlersTests
{
    private readonly IUnityOfWork _uow = Substitute.For<IUnityOfWork>();
    private readonly IDisruptionRepository _disruptionRepo = Substitute.For<IDisruptionRepository>();
    private readonly ILineRepository _lineRepo = Substitute.For<ILineRepository>();
    private readonly IScheduleRepository _scheduleRepo = Substitute.For<IScheduleRepository>();
    private readonly IOutboxRepository _outboxRepo = Substitute.For<IOutboxRepository>();
    private readonly ICorrelationContext _correlation = Substitute.For<ICorrelationContext>();

    public DisruptionHandlersTests()
    {
        _correlation.CorrelationId.Returns("corr-dis-1");
    }

    [Fact]
    [Trait("Requirement", "FR-DIS-01")]
    [Trait("Requirement", "NFR-CON-01")]
    public async Task CreateDisruptionHandler_PersistsDisruptionAndOutboxAtomically()
    {
        var s1 = Guid.NewGuid();
        var s2 = Guid.NewGuid();
        var line = new Line("L1", "Blue Line", 50, [s1, s2]);
        _lineRepo.GetByIdWithStopsAsync(line.Id, Arg.Any<CancellationToken>()).Returns(line);

        OutboxMessage? captured = null;
        _outboxRepo
            .When(x => x.AddAsync(Arg.Any<OutboxMessage>(), Arg.Any<CancellationToken>()))
            .Do(ci => captured = ci.Arg<OutboxMessage>());

        var sut = new CreateDisruptionHandler(_uow, _disruptionRepo, _lineRepo, _scheduleRepo, _outboxRepo, _correlation);
        var start = new DateTime(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc);
        var result = await sut.Handle(new CreateDisruptionCommand
        {
            Type = DisruptionType.Delay,
            Scope = DisruptionScope.Line,
            TargetLineId = line.Id,
            StartsAtUtc = start,
            EndsAtUtc = start.AddHours(2),
            DelayMinutes = 12,
            Description = "Signal maintenance"
        }, CancellationToken.None);

        result.Status.ShouldBe(ResultStatus.Created);
        captured.ShouldNotBeNull();
        captured!.EventType.ShouldBe("disruption.changed.v1");
        captured.CorrelationId.ShouldBe("corr-dis-1");
        captured.PayloadJson.ShouldContain("\"changeKind\":\"Created\"");
        await _uow.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Requirement", "FR-DIS-02")]
    [Trait("Requirement", "FR-SUB-04")]
    public async Task UpdateDisruptionHandler_AppliesQ03FiveMinuteThresholdForNotifications()
    {
        var lineId = Guid.NewGuid();
        var start = new DateTime(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc);
        var existing = new Disruption(
            DisruptionType.Delay, DisruptionScope.Line, lineId, null, null, start, start.AddHours(2), 10, "Traffic", null, start);
        _disruptionRepo.GetByIdWithStopsAsync(existing.Id, Arg.Any<CancellationToken>()).Returns(existing);

        var sut = new UpdateDisruptionHandler(_uow, _disruptionRepo, _lineRepo, _outboxRepo, _correlation);

        // Delta = 2 min (< 5 min): updates DB, does NOT emit notification outbox event (Q-03)
        var minorUpdate = await sut.Handle(new UpdateDisruptionCommand
        {
            Id = existing.Id,
            Type = DisruptionType.Delay,
            Scope = DisruptionScope.Line,
            TargetLineId = lineId,
            StartsAtUtc = start,
            EndsAtUtc = start.AddHours(2),
            DelayMinutes = 12,
            Description = "Traffic slightly worse"
        }, CancellationToken.None);

        minorUpdate.Status.ShouldBe(ResultStatus.Ok);
        await _outboxRepo.DidNotReceive().AddAsync(Arg.Any<OutboxMessage>(), Arg.Any<CancellationToken>());

        // Delta = 8 min (>= 5 min): emits Updated outbox event (Q-03)
        var majorUpdate = await sut.Handle(new UpdateDisruptionCommand
        {
            Id = existing.Id,
            Type = DisruptionType.Delay,
            Scope = DisruptionScope.Line,
            TargetLineId = lineId,
            StartsAtUtc = start,
            EndsAtUtc = start.AddHours(2),
            DelayMinutes = 20,
            Description = "Major congestion"
        }, CancellationToken.None);

        majorUpdate.Status.ShouldBe(ResultStatus.Ok);
        await _outboxRepo.Received(1).AddAsync(
            Arg.Is<OutboxMessage>(m => m.PayloadJson.Contains("\"delayDeltaMinutes\":8")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Requirement", "FR-DIS-02")]
    public async Task CloseDisruptionHandler_DoubleCloseReturnsConflictWithoutDuplicateEvent()
    {
        var lineId = Guid.NewGuid();
        var start = new DateTime(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc);
        var disruption = new Disruption(
            DisruptionType.Cancellation, DisruptionScope.Line, lineId, null, null, start, start.AddHours(1), null, "Strike", null, start);
        _disruptionRepo.GetByIdWithStopsAsync(disruption.Id, Arg.Any<CancellationToken>()).Returns(disruption);

        var sut = new CloseDisruptionHandler(_uow, _disruptionRepo, _lineRepo, _outboxRepo, _correlation);

        var first = await sut.Handle(new CloseDisruptionCommand { Id = disruption.Id }, CancellationToken.None);
        first.Status.ShouldBe(ResultStatus.Ok);

        var second = await sut.Handle(new CloseDisruptionCommand { Id = disruption.Id }, CancellationToken.None);
        second.Status.ShouldBe(ResultStatus.Conflict);

        await _outboxRepo.Received(1).AddAsync(Arg.Any<OutboxMessage>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Requirement", "CON-ARC-04")]
    [Trait("Requirement", "FR-DIS-01")]
    public void CreateDisruptionCommand_DeserializesStringAndIntegerEnums_WhileApiResultStatusStaysNumeric()
    {
        var webOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        var fromStrings = JsonSerializer.Deserialize<CreateDisruptionCommand>(
            """{"type":"Delay","scope":"Line","delayMinutes":10,"description":"Traffic"}""",
            webOptions);
        fromStrings.ShouldNotBeNull();
        fromStrings!.Type.ShouldBe(DisruptionType.Delay);
        fromStrings.Scope.ShouldBe(DisruptionScope.Line);

        var fromInts = JsonSerializer.Deserialize<CreateDisruptionCommand>(
            """{"type":2,"scope":3,"description":"Cancelled"}""",
            webOptions);
        fromInts.ShouldNotBeNull();
        fromInts!.Type.ShouldBe(DisruptionType.Cancellation);
        fromInts.Scope.ShouldBe(DisruptionScope.Trip);

        var resultJson = JsonSerializer.Serialize(ApiResult<CreatedId>.Created(new CreatedId(Guid.NewGuid())), webOptions);
        resultJson.ShouldContain("\"status\":1");
    }
}
