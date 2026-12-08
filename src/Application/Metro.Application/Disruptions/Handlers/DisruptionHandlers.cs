using System.Text.Json;
using Metro.Application.Disruptions.Commands;
using Metro.Application.Disruptions.Queries;
using Metro.Application.Disruptions.Repositories;
using Metro.Application.Messaging;
using Metro.Application.Network.Handlers;
using Metro.Application.Results;
using Metro.Domain.Disruptions.Entities;
using Metro.Domain.Disruptions.Enums;
using Metro.Domain.Disruptions.Repositories;
using Metro.Domain.Messaging;
using Metro.Domain.Network.Repositories;
using Metro.Messaging.Contracts;
using Metro.Shared.Data;

namespace Metro.Application.Disruptions.Handlers
{
    public sealed class CreateDisruptionHandler : IHandler<CreateDisruptionCommand, CreatedId>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly IDisruptionRepository _disruptionRepository;
        private readonly ILineRepository _lineRepository;
        private readonly IScheduleRepository _scheduleRepository;
        private readonly IOutboxRepository _outboxRepository;
        private readonly ICorrelationContext _correlationContext;

        public CreateDisruptionHandler(
            IUnityOfWork unityOfWork,
            IDisruptionRepository disruptionRepository,
            ILineRepository lineRepository,
            IScheduleRepository scheduleRepository,
            IOutboxRepository outboxRepository,
            ICorrelationContext correlationContext)
        {
            _unityOfWork = unityOfWork;
            _disruptionRepository = disruptionRepository;
            _lineRepository = lineRepository;
            _scheduleRepository = scheduleRepository;
            _outboxRepository = outboxRepository;
            _correlationContext = correlationContext;
        }

        public async Task<ApiResult<CreatedId>> Handle(CreateDisruptionCommand request, CancellationToken cancellationToken)
        {
            var resolvedLineId = request.TargetLineId;
            if (request.Scope == DisruptionScope.Trip && request.TargetTripTemplateId.HasValue && !resolvedLineId.HasValue)
            {
                var trip = await _scheduleRepository.GetTripTemplateByIdAsync(request.TargetTripTemplateId.Value, cancellationToken);
                if (trip is null)
                {
                    return ApiResult<CreatedId>.NotFound("Target scheduled trip template not found.");
                }

                resolvedLineId = trip.LineId;
            }

            if (resolvedLineId.HasValue)
            {
                var line = await _lineRepository.GetByIdWithStopsAsync(resolvedLineId.Value, cancellationToken);
                if (line is null)
                {
                    return ApiResult<CreatedId>.NotFound("Target line not found.");
                }
            }

            var now = DateTime.UtcNow;
            var disruption = new Disruption(
                request.Type,
                request.Scope,
                resolvedLineId,
                request.TargetTripTemplateId,
                request.TargetDate,
                request.StartsAtUtc,
                request.EndsAtUtc,
                request.DelayMinutes,
                request.Description,
                request.AffectedStopIds,
                now);

            var stopIds = await ResolveEventStopIdsAsync(disruption, cancellationToken);
            var outboxMessage = DisruptionOutboxFactory.Create(
                disruption,
                changeKind: "Created",
                delayDeltaMinutes: disruption.DelayMinutes,
                stopIds,
                _correlationContext.CorrelationId,
                now);

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _disruptionRepository.CreateAsync(disruption, cancellationToken);
                await _outboxRepository.AddAsync(outboxMessage, cancellationToken);
                await _unityOfWork.CommitAsync(cancellationToken);
                return ApiResult<CreatedId>.Created(new CreatedId(disruption.Id));
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }

        private async Task<IReadOnlyList<Guid>> ResolveEventStopIdsAsync(Disruption disruption, CancellationToken cancellationToken)
        {
            var ids = disruption.AffectedStops.Select(s => s.StopId).ToHashSet();
            if (disruption.TargetLineId.HasValue && ids.Count == 0)
            {
                var line = await _lineRepository.GetByIdWithStopsAsync(disruption.TargetLineId.Value, cancellationToken);
                if (line is not null)
                {
                    foreach (var stop in line.Stops)
                    {
                        ids.Add(stop.StopId);
                    }
                }
            }

            return ids.ToList();
        }
    }

    public sealed class UpdateDisruptionHandler : IHandler<UpdateDisruptionCommand, object?>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly IDisruptionRepository _disruptionRepository;
        private readonly ILineRepository _lineRepository;
        private readonly IOutboxRepository _outboxRepository;
        private readonly ICorrelationContext _correlationContext;

        public UpdateDisruptionHandler(
            IUnityOfWork unityOfWork,
            IDisruptionRepository disruptionRepository,
            ILineRepository lineRepository,
            IOutboxRepository outboxRepository,
            ICorrelationContext correlationContext)
        {
            _unityOfWork = unityOfWork;
            _disruptionRepository = disruptionRepository;
            _lineRepository = lineRepository;
            _outboxRepository = outboxRepository;
            _correlationContext = correlationContext;
        }

        public async Task<ApiResult<object?>> Handle(UpdateDisruptionCommand request, CancellationToken cancellationToken)
        {
            var disruption = await _disruptionRepository.GetByIdWithStopsAsync(request.Id, cancellationToken);
            if (disruption is null)
            {
                return ApiResult<object?>.NotFound("Disruption not found.");
            }

            if (disruption.Status == DisruptionStatus.Closed)
            {
                return ApiResult<object?>.Conflict("Closed disruptions cannot be updated.");
            }

            var previousType = disruption.Type;
            var previousScope = disruption.Scope;
            var previousDelay = disruption.DelayMinutes;

            disruption.Update(
                request.Type,
                request.Scope,
                request.TargetLineId,
                request.TargetTripTemplateId,
                request.TargetDate,
                request.StartsAtUtc,
                request.EndsAtUtc,
                request.DelayMinutes,
                request.Description,
                request.AffectedStopIds);

            var delayDelta = (request.DelayMinutes.HasValue || previousDelay.HasValue)
                ? Math.Abs((request.DelayMinutes ?? 0) - (previousDelay ?? 0))
                : (int?)null;

            // Q-03 (accepted 2026-12-03): notify on update when delay changes by >= 5 minutes (or type/scope changes).
            var shouldNotify = (delayDelta.HasValue && delayDelta.Value >= 5)
                || previousType != request.Type
                || previousScope != request.Scope;

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _disruptionRepository.UpdateAsync(disruption, cancellationToken);

                if (shouldNotify)
                {
                    var stopIds = disruption.AffectedStops.Select(s => s.StopId).ToHashSet();
                    if (disruption.TargetLineId.HasValue && stopIds.Count == 0)
                    {
                        var line = await _lineRepository.GetByIdWithStopsAsync(disruption.TargetLineId.Value, cancellationToken);
                        if (line is not null)
                        {
                            foreach (var stop in line.Stops)
                            {
                                stopIds.Add(stop.StopId);
                            }
                        }
                    }

                    var outboxMessage = DisruptionOutboxFactory.Create(
                        disruption,
                        changeKind: "Updated",
                        delayDeltaMinutes: delayDelta,
                        stopIds.ToList(),
                        _correlationContext.CorrelationId,
                        DateTime.UtcNow);
                    await _outboxRepository.AddAsync(outboxMessage, cancellationToken);
                }

                await _unityOfWork.CommitAsync(cancellationToken);
                return ApiResult<object?>.Ok(message: "Disruption updated successfully.");
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }
    }

    public sealed class CloseDisruptionHandler : IHandler<CloseDisruptionCommand, object?>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly IDisruptionRepository _disruptionRepository;
        private readonly ILineRepository _lineRepository;
        private readonly IOutboxRepository _outboxRepository;
        private readonly ICorrelationContext _correlationContext;

        public CloseDisruptionHandler(
            IUnityOfWork unityOfWork,
            IDisruptionRepository disruptionRepository,
            ILineRepository lineRepository,
            IOutboxRepository outboxRepository,
            ICorrelationContext correlationContext)
        {
            _unityOfWork = unityOfWork;
            _disruptionRepository = disruptionRepository;
            _lineRepository = lineRepository;
            _outboxRepository = outboxRepository;
            _correlationContext = correlationContext;
        }

        public async Task<ApiResult<object?>> Handle(CloseDisruptionCommand request, CancellationToken cancellationToken)
        {
            var disruption = await _disruptionRepository.GetByIdWithStopsAsync(request.Id, cancellationToken);
            if (disruption is null)
            {
                return ApiResult<object?>.NotFound("Disruption not found.");
            }

            var now = DateTime.UtcNow;
            if (!disruption.Close(now))
            {
                return ApiResult<object?>.Conflict("Disruption is already closed.");
            }

            var stopIds = disruption.AffectedStops.Select(s => s.StopId).ToHashSet();
            if (disruption.TargetLineId.HasValue && stopIds.Count == 0)
            {
                var line = await _lineRepository.GetByIdWithStopsAsync(disruption.TargetLineId.Value, cancellationToken);
                if (line is not null)
                {
                    foreach (var stop in line.Stops)
                    {
                        stopIds.Add(stop.StopId);
                    }
                }
            }

            var outboxMessage = DisruptionOutboxFactory.Create(
                disruption,
                changeKind: "Closed",
                delayDeltaMinutes: null,
                stopIds.ToList(),
                _correlationContext.CorrelationId,
                now);

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _disruptionRepository.UpdateAsync(disruption, cancellationToken);
                await _outboxRepository.AddAsync(outboxMessage, cancellationToken);
                await _unityOfWork.CommitAsync(cancellationToken);
                return ApiResult<object?>.Ok(message: "Disruption closed successfully.");
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }
    }

    public sealed class ListActiveDisruptionsHandler : IQueryHandler<ListActiveDisruptionsQuery, ApiResult<IReadOnlyList<DisruptionViewModel>>>
    {
        private readonly IDisruptionQueryRepository _disruptionQueryRepository;

        public ListActiveDisruptionsHandler(IDisruptionQueryRepository disruptionQueryRepository)
        {
            _disruptionQueryRepository = disruptionQueryRepository;
        }

        public async Task<ApiResult<IReadOnlyList<DisruptionViewModel>>> Handle(
            ListActiveDisruptionsQuery request,
            CancellationToken cancellationToken)
        {
            var list = await _disruptionQueryRepository.ListActiveAsync(cancellationToken);
            return ApiResult<IReadOnlyList<DisruptionViewModel>>.Ok(list);
        }
    }

    internal static class DisruptionOutboxFactory
    {
        public static OutboxMessage Create(
            Disruption disruption,
            string changeKind,
            int? delayDeltaMinutes,
            IReadOnlyList<Guid> stopIds,
            string correlationId,
            DateTime occurredAtUtc)
        {
            var messageId = Guid.NewGuid();
            var tripIds = disruption.TargetTripTemplateId.HasValue
                ? new List<Guid> { disruption.TargetTripTemplateId.Value }
                : new List<Guid>();

            var evt = new DisruptionChangedEventV1
            {
                MessageId = messageId,
                SchemaVersion = EventSchemaVersions.V1,
                OccurredAtUtc = occurredAtUtc,
                CorrelationId = correlationId,
                DisruptionId = disruption.Id,
                ChangeKind = changeKind,
                DisruptionType = disruption.Type.ToString(),
                Scope = disruption.Scope.ToString(),
                LineId = disruption.TargetLineId,
                StopIds = stopIds,
                TripTemplateIds = tripIds,
                StartsAtUtc = disruption.StartsAtUtc,
                EndsAtUtc = disruption.EndsAtUtc,
                DelayMinutes = disruption.DelayMinutes,
                DelayDeltaMinutes = delayDeltaMinutes,
                Summary = disruption.Description
            };

            var payload = JsonSerializer.Serialize(evt, JsonDefaults.CamelCase);
            return new OutboxMessage(
                messageId,
                EventTypes.DisruptionChangedV1,
                EventSchemaVersions.V1,
                correlationId,
                payload,
                occurredAtUtc);
        }
    }
}
