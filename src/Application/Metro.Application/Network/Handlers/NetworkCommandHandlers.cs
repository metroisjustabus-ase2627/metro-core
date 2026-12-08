using System.Text.Json;
using Metro.Application.Messaging;
using Metro.Application.Network.Commands;
using Metro.Application.Results;
using Metro.Domain.Messaging;
using Metro.Domain.Network.Entities;
using Metro.Domain.Network.Repositories;
using Metro.Messaging.Contracts;
using Metro.Shared.Data;

namespace Metro.Application.Network.Handlers
{
    public sealed class CreateStopHandler : IHandler<CreateStopCommand, CreatedId>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly IStopRepository _stopRepository;

        public CreateStopHandler(IUnityOfWork unityOfWork, IStopRepository stopRepository)
        {
            _unityOfWork = unityOfWork;
            _stopRepository = stopRepository;
        }

        public async Task<ApiResult<CreatedId>> Handle(CreateStopCommand request, CancellationToken cancellationToken)
        {
            var code = request.Code.Trim().ToUpperInvariant();
            var existing = await _stopRepository.GetByCodeAsync(code, cancellationToken);
            if (existing is not null)
            {
                return ApiResult<CreatedId>.Conflict($"Stop code '{code}' already exists.");
            }

            var stop = new Stop(code, request.Name);

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _stopRepository.CreateAsync(stop, cancellationToken);
                await _unityOfWork.CommitAsync(cancellationToken);
                return ApiResult<CreatedId>.Created(new CreatedId(stop.Id));
            }
            catch (Exception ex) when (DatabaseExceptionInspector.IsUniqueViolation(ex))
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                return ApiResult<CreatedId>.Conflict($"Stop code '{code}' already exists.");
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }
    }

    public sealed class UpdateStopHandler : IHandler<UpdateStopCommand, object?>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly IStopRepository _stopRepository;

        public UpdateStopHandler(IUnityOfWork unityOfWork, IStopRepository stopRepository)
        {
            _unityOfWork = unityOfWork;
            _stopRepository = stopRepository;
        }

        public async Task<ApiResult<object?>> Handle(UpdateStopCommand request, CancellationToken cancellationToken)
        {
            var stop = await _stopRepository.GetByIdAsync(request.Id, cancellationToken);
            if (stop is null)
            {
                return ApiResult<object?>.NotFound("Stop not found.");
            }

            var code = request.Code.Trim().ToUpperInvariant();
            var duplicate = await _stopRepository.GetByCodeAsync(code, cancellationToken);
            if (duplicate is not null && duplicate.Id != stop.Id)
            {
                return ApiResult<object?>.Conflict($"Stop code '{code}' already exists.");
            }

            stop.Update(code, request.Name, request.IsActive);

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _stopRepository.UpdateAsync(stop, cancellationToken);
                await _unityOfWork.CommitAsync(cancellationToken);
                return ApiResult<object?>.Ok(message: "Stop updated successfully.");
            }
            catch (Exception ex) when (DatabaseExceptionInspector.IsUniqueViolation(ex))
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                return ApiResult<object?>.Conflict($"Stop code '{code}' already exists.");
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }
    }

    public sealed class DeactivateStopHandler : IHandler<DeactivateStopCommand, object?>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly IStopRepository _stopRepository;
        private readonly ILineRepository _lineRepository;
        private readonly IOutboxRepository _outboxRepository;
        private readonly ICorrelationContext _correlationContext;

        public DeactivateStopHandler(
            IUnityOfWork unityOfWork,
            IStopRepository stopRepository,
            ILineRepository lineRepository,
            IOutboxRepository outboxRepository,
            ICorrelationContext correlationContext)
        {
            _unityOfWork = unityOfWork;
            _stopRepository = stopRepository;
            _lineRepository = lineRepository;
            _outboxRepository = outboxRepository;
            _correlationContext = correlationContext;
        }

        public async Task<ApiResult<object?>> Handle(DeactivateStopCommand request, CancellationToken cancellationToken)
        {
            var stop = await _stopRepository.GetByIdAsync(request.Id, cancellationToken);
            if (stop is null)
            {
                return ApiResult<object?>.NotFound("Stop not found.");
            }

            var affectedLines = await _lineRepository.GetActiveLinesContainingStopAsync(stop.Id, cancellationToken);
            stop.Deactivate();

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _stopRepository.UpdateAsync(stop, cancellationToken);

                foreach (var line in affectedLines)
                {
                    await AddNetworkChangedEventAsync(
                        "StopDeactivated",
                        line.Id,
                        [stop.Id],
                        [],
                        $"Stop {stop.Code} ({stop.Name}) was deactivated on line {line.Code}.",
                        cancellationToken);
                }

                await _unityOfWork.CommitAsync(cancellationToken);
                return ApiResult<object?>.Ok(message: "Stop deactivated successfully.");
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }

        private Task AddNetworkChangedEventAsync(
            string changeKind,
            Guid? lineId,
            IReadOnlyList<Guid> stopIds,
            IReadOnlyList<Guid> tripTemplateIds,
            string summary,
            CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            var messageId = Guid.NewGuid();
            var correlationId = _correlationContext.CorrelationId;
            var evt = new NetworkChangedEventV1
            {
                MessageId = messageId,
                SchemaVersion = EventSchemaVersions.V1,
                OccurredAtUtc = now,
                CorrelationId = correlationId,
                ChangeKind = changeKind,
                LineId = lineId,
                StopIds = stopIds,
                TripTemplateIds = tripTemplateIds,
                AffectedHorizonDays = 7,
                Summary = summary
            };

            var payload = JsonSerializer.Serialize(evt, JsonDefaults.CamelCase);
            var outbox = new OutboxMessage(messageId, EventTypes.NetworkChangedV1, EventSchemaVersions.V1, correlationId, payload, now);
            return _outboxRepository.AddAsync(outbox, cancellationToken);
        }
    }

    public sealed class CreateLineHandler : IHandler<CreateLineCommand, CreatedId>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly ILineRepository _lineRepository;
        private readonly IStopRepository _stopRepository;

        public CreateLineHandler(
            IUnityOfWork unityOfWork,
            ILineRepository lineRepository,
            IStopRepository stopRepository)
        {
            _unityOfWork = unityOfWork;
            _lineRepository = lineRepository;
            _stopRepository = stopRepository;
        }

        public async Task<ApiResult<CreatedId>> Handle(CreateLineCommand request, CancellationToken cancellationToken)
        {
            var code = request.Code.Trim().ToUpperInvariant();
            var existing = await _lineRepository.GetByCodeAsync(code, cancellationToken);
            if (existing is not null)
            {
                return ApiResult<CreatedId>.Conflict($"Line code '{code}' already exists.");
            }

            var stops = await _stopRepository.GetByIdsAsync(request.StopIds, cancellationToken);
            if (stops.Count != request.StopIds.Count || stops.Any(s => !s.IsActive))
            {
                return ApiResult<CreatedId>.BadRequest("All referenced stops must exist and be active.");
            }

            var line = new Line(code, request.Name, request.DefaultCapacity, request.StopIds);

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _lineRepository.CreateAsync(line, cancellationToken);
                await _unityOfWork.CommitAsync(cancellationToken);
                return ApiResult<CreatedId>.Created(new CreatedId(line.Id));
            }
            catch (Exception ex) when (DatabaseExceptionInspector.IsUniqueViolation(ex))
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                return ApiResult<CreatedId>.Conflict($"Line code '{code}' already exists.");
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }
    }

    public sealed class UpdateLineHandler : IHandler<UpdateLineCommand, object?>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly ILineRepository _lineRepository;
        private readonly IStopRepository _stopRepository;
        private readonly IOutboxRepository _outboxRepository;
        private readonly ICorrelationContext _correlationContext;

        public UpdateLineHandler(
            IUnityOfWork unityOfWork,
            ILineRepository lineRepository,
            IStopRepository stopRepository,
            IOutboxRepository outboxRepository,
            ICorrelationContext correlationContext)
        {
            _unityOfWork = unityOfWork;
            _lineRepository = lineRepository;
            _stopRepository = stopRepository;
            _outboxRepository = outboxRepository;
            _correlationContext = correlationContext;
        }

        public async Task<ApiResult<object?>> Handle(UpdateLineCommand request, CancellationToken cancellationToken)
        {
            var line = await _lineRepository.GetByIdWithStopsAsync(request.Id, cancellationToken);
            if (line is null)
            {
                return ApiResult<object?>.NotFound("Line not found.");
            }

            var code = request.Code.Trim().ToUpperInvariant();
            var duplicate = await _lineRepository.GetByCodeAsync(code, cancellationToken);
            if (duplicate is not null && duplicate.Id != line.Id)
            {
                return ApiResult<object?>.Conflict($"Line code '{code}' already exists.");
            }

            var stops = await _stopRepository.GetByIdsAsync(request.StopIds, cancellationToken);
            if (stops.Count != request.StopIds.Count || stops.Any(s => !s.IsActive))
            {
                return ApiResult<object?>.BadRequest("All referenced stops must exist and be active.");
            }

            var affectedStopIds = line.Stops.Select(s => s.StopId)
                .Concat(request.StopIds)
                .Distinct()
                .ToList();

            line.Update(code, request.Name, request.DefaultCapacity, request.StopIds, request.IsActive);

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _lineRepository.UpdateAsync(line, cancellationToken);

                var now = DateTime.UtcNow;
                var messageId = Guid.NewGuid();
                var correlationId = _correlationContext.CorrelationId;
                var evt = new NetworkChangedEventV1
                {
                    MessageId = messageId,
                    SchemaVersion = EventSchemaVersions.V1,
                    OccurredAtUtc = now,
                    CorrelationId = correlationId,
                    ChangeKind = "LineUpdated",
                    LineId = line.Id,
                    StopIds = affectedStopIds,
                    TripTemplateIds = [],
                    AffectedHorizonDays = 7,
                    Summary = $"Line {line.Code} ({line.Name}) configuration was updated."
                };

                await _outboxRepository.AddAsync(
                    new OutboxMessage(
                        messageId,
                        EventTypes.NetworkChangedV1,
                        EventSchemaVersions.V1,
                        correlationId,
                        JsonSerializer.Serialize(evt, JsonDefaults.CamelCase),
                        now),
                    cancellationToken);

                await _unityOfWork.CommitAsync(cancellationToken);
                return ApiResult<object?>.Ok(message: "Line updated successfully.");
            }
            catch (Exception ex) when (DatabaseExceptionInspector.IsUniqueViolation(ex))
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                return ApiResult<object?>.Conflict($"Line code '{code}' already exists.");
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }
    }

    public sealed class DeactivateLineHandler : IHandler<DeactivateLineCommand, object?>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly ILineRepository _lineRepository;
        private readonly IOutboxRepository _outboxRepository;
        private readonly ICorrelationContext _correlationContext;

        public DeactivateLineHandler(
            IUnityOfWork unityOfWork,
            ILineRepository lineRepository,
            IOutboxRepository outboxRepository,
            ICorrelationContext correlationContext)
        {
            _unityOfWork = unityOfWork;
            _lineRepository = lineRepository;
            _outboxRepository = outboxRepository;
            _correlationContext = correlationContext;
        }

        public async Task<ApiResult<object?>> Handle(DeactivateLineCommand request, CancellationToken cancellationToken)
        {
            var line = await _lineRepository.GetByIdWithStopsAsync(request.Id, cancellationToken);
            if (line is null)
            {
                return ApiResult<object?>.NotFound("Line not found.");
            }

            line.Deactivate();

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _lineRepository.UpdateAsync(line, cancellationToken);

                var now = DateTime.UtcNow;
                var messageId = Guid.NewGuid();
                var correlationId = _correlationContext.CorrelationId;
                var evt = new NetworkChangedEventV1
                {
                    MessageId = messageId,
                    SchemaVersion = EventSchemaVersions.V1,
                    OccurredAtUtc = now,
                    CorrelationId = correlationId,
                    ChangeKind = "LineDeactivated",
                    LineId = line.Id,
                    StopIds = line.Stops.Select(s => s.StopId).Distinct().ToList(),
                    TripTemplateIds = [],
                    AffectedHorizonDays = 7,
                    Summary = $"Line {line.Code} ({line.Name}) was deactivated."
                };

                await _outboxRepository.AddAsync(
                    new OutboxMessage(
                        messageId,
                        EventTypes.NetworkChangedV1,
                        EventSchemaVersions.V1,
                        correlationId,
                        JsonSerializer.Serialize(evt, JsonDefaults.CamelCase),
                        now),
                    cancellationToken);

                await _unityOfWork.CommitAsync(cancellationToken);
                return ApiResult<object?>.Ok(message: "Line deactivated successfully.");
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }
    }

    public sealed class UpsertScheduleHandler : IHandler<UpsertScheduleCommand, CreatedId>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly ILineRepository _lineRepository;
        private readonly IScheduleRepository _scheduleRepository;
        private readonly IOutboxRepository _outboxRepository;
        private readonly ICorrelationContext _correlationContext;

        public UpsertScheduleHandler(
            IUnityOfWork unityOfWork,
            ILineRepository lineRepository,
            IScheduleRepository scheduleRepository,
            IOutboxRepository outboxRepository,
            ICorrelationContext correlationContext)
        {
            _unityOfWork = unityOfWork;
            _lineRepository = lineRepository;
            _scheduleRepository = scheduleRepository;
            _outboxRepository = outboxRepository;
            _correlationContext = correlationContext;
        }

        public async Task<ApiResult<CreatedId>> Handle(UpsertScheduleCommand request, CancellationToken cancellationToken)
        {
            var line = await _lineRepository.GetByIdWithStopsAsync(request.LineId, cancellationToken);
            if (line is null || !line.IsActive)
            {
                return ApiResult<CreatedId>.NotFound("Active line not found.");
            }

            var expectedStopIds = line.Stops.OrderBy(s => s.OrderIndex).Select(s => s.StopId).ToList();
            foreach (var tripInput in request.Trips)
            {
                var submittedStopIds = tripInput.StopTimes.Select(st => st.StopId).ToList();
                if (!submittedStopIds.SequenceEqual(expectedStopIds))
                {
                    return ApiResult<CreatedId>.BadRequest(
                        "Each trip's StopTimes must match all stops of the line in exact configured order.");
                }
            }

            var effectiveFrom = request.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var existingSchedule = await _scheduleRepository.GetCurrentActiveAsync(line.Id, request.ServiceDayType, cancellationToken);

            var newSchedule = new Schedule(line.Id, request.ServiceDayType, effectiveFrom);
            foreach (var tripInput in request.Trips)
            {
                var trip = new ScheduledTripTemplate(
                    newSchedule.Id,
                    line.Id,
                    tripInput.StopTimes.Select(st => (st.StopId, st.ExpectedTime)),
                    tripInput.CapacityOverride);
                newSchedule.AddTrip(trip);
            }

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                if (existingSchedule is not null)
                {
                    existingSchedule.CloseEffectiveRange(effectiveFrom.AddDays(-1));
                    await _scheduleRepository.UpdateAsync(existingSchedule, cancellationToken);
                }

                await _scheduleRepository.CreateAsync(newSchedule, cancellationToken);

                var now = DateTime.UtcNow;
                var messageId = Guid.NewGuid();
                var correlationId = _correlationContext.CorrelationId;
                var evt = new NetworkChangedEventV1
                {
                    MessageId = messageId,
                    SchemaVersion = EventSchemaVersions.V1,
                    OccurredAtUtc = now,
                    CorrelationId = correlationId,
                    ChangeKind = "ScheduleUpdated",
                    LineId = line.Id,
                    StopIds = expectedStopIds,
                    TripTemplateIds = newSchedule.Trips.Select(t => t.Id).ToList(),
                    AffectedHorizonDays = 7,
                    Summary = $"Schedule for line {line.Code} ({request.ServiceDayType}) updated effective {effectiveFrom:yyyy-MM-dd}."
                };

                await _outboxRepository.AddAsync(
                    new OutboxMessage(
                        messageId,
                        EventTypes.NetworkChangedV1,
                        EventSchemaVersions.V1,
                        correlationId,
                        JsonSerializer.Serialize(evt, JsonDefaults.CamelCase),
                        now),
                    cancellationToken);

                await _unityOfWork.CommitAsync(cancellationToken);
                return ApiResult<CreatedId>.Created(new CreatedId(newSchedule.Id));
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }
    }

    public sealed class UpdateTripCapacityHandler : IHandler<UpdateTripCapacityCommand, object?>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly IScheduleRepository _scheduleRepository;

        public UpdateTripCapacityHandler(IUnityOfWork unityOfWork, IScheduleRepository scheduleRepository)
        {
            _unityOfWork = unityOfWork;
            _scheduleRepository = scheduleRepository;
        }

        public async Task<ApiResult<object?>> Handle(UpdateTripCapacityCommand request, CancellationToken cancellationToken)
        {
            var trip = await _scheduleRepository.GetTripTemplateByIdAsync(request.TripTemplateId, cancellationToken);
            if (trip is null)
            {
                return ApiResult<object?>.NotFound("Scheduled trip template not found.");
            }

            trip.SetCapacityOverride(request.CapacityOverride);

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _scheduleRepository.UpdateTripTemplateAsync(trip, cancellationToken);
                await _unityOfWork.CommitAsync(cancellationToken);
                return ApiResult<object?>.Ok(message: "Trip capacity override updated successfully.");
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }
    }

    internal static class JsonDefaults
    {
        public static readonly JsonSerializerOptions CamelCase = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
    }
}
