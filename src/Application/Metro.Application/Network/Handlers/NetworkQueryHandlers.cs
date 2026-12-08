using Metro.Application.Disruptions.Repositories;
using Metro.Application.Messaging;
using Metro.Application.Network.Queries;
using Metro.Application.Network.Repositories;
using Metro.Application.Network.ViewModels;
using Metro.Application.Results;
using Metro.Domain.Disruptions.Services;
using Metro.Domain.Network.Services;
using Metro.Domain.Occupancy.Services;

namespace Metro.Application.Network.Handlers
{
    public sealed class ListStopsHandler : IQueryHandler<ListStopsQuery, ApiResult<IReadOnlyList<StopDto>>>
    {
        private readonly INetworkQueryRepository _networkQueryRepository;

        public ListStopsHandler(INetworkQueryRepository networkQueryRepository)
        {
            _networkQueryRepository = networkQueryRepository;
        }

        public async Task<ApiResult<IReadOnlyList<StopDto>>> Handle(ListStopsQuery request, CancellationToken cancellationToken)
        {
            var stops = await _networkQueryRepository.ListActiveStopsAsync(cancellationToken);
            return ApiResult<IReadOnlyList<StopDto>>.Ok(stops);
        }
    }

    public sealed class ListLinesHandler : IQueryHandler<ListLinesQuery, ApiResult<IReadOnlyList<LineDto>>>
    {
        private readonly INetworkQueryRepository _networkQueryRepository;

        public ListLinesHandler(INetworkQueryRepository networkQueryRepository)
        {
            _networkQueryRepository = networkQueryRepository;
        }

        public async Task<ApiResult<IReadOnlyList<LineDto>>> Handle(ListLinesQuery request, CancellationToken cancellationToken)
        {
            var lines = await _networkQueryRepository.ListActiveLinesWithStopsAsync(cancellationToken);
            return ApiResult<IReadOnlyList<LineDto>>.Ok(lines);
        }
    }

    public sealed class GetLineTripsByDateHandler : IQueryHandler<GetLineTripsByDateQuery, ApiResult<IReadOnlyList<ScheduledTripDetailDto>>>
    {
        private readonly INetworkQueryRepository _networkQueryRepository;
        private readonly IDisruptionQueryRepository _disruptionQueryRepository;

        public GetLineTripsByDateHandler(
            INetworkQueryRepository networkQueryRepository,
            IDisruptionQueryRepository disruptionQueryRepository)
        {
            _networkQueryRepository = networkQueryRepository;
            _disruptionQueryRepository = disruptionQueryRepository;
        }

        public async Task<ApiResult<IReadOnlyList<ScheduledTripDetailDto>>> Handle(
            GetLineTripsByDateQuery request,
            CancellationToken cancellationToken)
        {
            var line = await _networkQueryRepository.GetActiveLineAsync(request.LineId, cancellationToken);
            if (line is null)
            {
                return ApiResult<IReadOnlyList<ScheduledTripDetailDto>>.NotFound("Line not found.");
            }

            var serviceDayType = ServiceDayResolver.Resolve(request.Date);
            var trips = await _networkQueryRepository.GetLineTripsForDateAsync(request.LineId, serviceDayType, request.Date, cancellationToken);
            var activeDisruptions = await _disruptionQueryRepository.GetActiveSnapshotsAsync(cancellationToken);

            var result = trips
                .Select(trip => TripProjectionHelper.ToDetailDto(trip, request.Date, serviceDayType.ToString(), activeDisruptions))
                .OrderBy(t => t.StopTimes.FirstOrDefault()?.ScheduledTime ?? TimeOnly.MinValue)
                .ToList();

            return ApiResult<IReadOnlyList<ScheduledTripDetailDto>>.Ok(result);
        }
    }

    public sealed class GetStopTripsByDateHandler : IQueryHandler<GetStopTripsByDateQuery, ApiResult<IReadOnlyList<StopTripDto>>>
    {
        private readonly INetworkQueryRepository _networkQueryRepository;
        private readonly IDisruptionQueryRepository _disruptionQueryRepository;

        public GetStopTripsByDateHandler(
            INetworkQueryRepository networkQueryRepository,
            IDisruptionQueryRepository disruptionQueryRepository)
        {
            _networkQueryRepository = networkQueryRepository;
            _disruptionQueryRepository = disruptionQueryRepository;
        }

        public async Task<ApiResult<IReadOnlyList<StopTripDto>>> Handle(
            GetStopTripsByDateQuery request,
            CancellationToken cancellationToken)
        {
            var stop = await _networkQueryRepository.GetActiveStopAsync(request.StopId, cancellationToken);
            if (stop is null)
            {
                return ApiResult<IReadOnlyList<StopTripDto>>.NotFound("Stop not found.");
            }

            var serviceDayType = ServiceDayResolver.Resolve(request.Date);
            var trips = await _networkQueryRepository.GetStopTripsForDateAsync(request.StopId, serviceDayType, request.Date, cancellationToken);
            var activeDisruptions = await _disruptionQueryRepository.GetActiveSnapshotsAsync(cancellationToken);

            var results = new List<StopTripDto>();
            foreach (var trip in trips)
            {
                var detail = TripProjectionHelper.ToDetailDto(trip, request.Date, serviceDayType.ToString(), activeDisruptions);
                var stopTime = detail.StopTimes.FirstOrDefault(st => st.StopId == request.StopId);
                if (stopTime is null)
                {
                    continue;
                }

                results.Add(new StopTripDto(
                    detail.TripTemplateId,
                    detail.LineId,
                    detail.LineCode,
                    detail.LineName,
                    request.Date,
                    request.StopId,
                    stopTime.ScheduledTime,
                    stopTime.ExpectedTime,
                    detail.IsCancelled,
                    stopTime.IsSkipped,
                    detail.EffectiveDelayMinutes,
                    detail.OccupancyLevel,
                    detail.ActiveDisruptions));
            }

            var ordered = results.OrderBy(r => r.ScheduledTime).ToList();
            return ApiResult<IReadOnlyList<StopTripDto>>.Ok(ordered);
        }
    }

    public sealed class GetScheduledTripDetailHandler : IQueryHandler<GetScheduledTripDetailQuery, ApiResult<ScheduledTripDetailDto>>
    {
        private readonly INetworkQueryRepository _networkQueryRepository;
        private readonly IDisruptionQueryRepository _disruptionQueryRepository;

        public GetScheduledTripDetailHandler(
            INetworkQueryRepository networkQueryRepository,
            IDisruptionQueryRepository disruptionQueryRepository)
        {
            _networkQueryRepository = networkQueryRepository;
            _disruptionQueryRepository = disruptionQueryRepository;
        }

        public async Task<ApiResult<ScheduledTripDetailDto>> Handle(
            GetScheduledTripDetailQuery request,
            CancellationToken cancellationToken)
        {
            var trip = await _networkQueryRepository.GetTripReadModelAsync(request.TripTemplateId, request.Date, cancellationToken);
            if (trip is null)
            {
                return ApiResult<ScheduledTripDetailDto>.NotFound("Scheduled trip not found.");
            }

            var serviceDayType = ServiceDayResolver.Resolve(request.Date);
            var activeDisruptions = await _disruptionQueryRepository.GetActiveSnapshotsAsync(cancellationToken);
            var dto = TripProjectionHelper.ToDetailDto(trip, request.Date, serviceDayType.ToString(), activeDisruptions);
            return ApiResult<ScheduledTripDetailDto>.Ok(dto);
        }
    }

    internal static class TripProjectionHelper
    {
        public static ScheduledTripDetailDto ToDetailDto(
            TripReadModel trip,
            DateOnly date,
            string serviceDayType,
            IReadOnlyList<ActiveDisruptionSnapshot> activeDisruptions)
        {
            var rawStopTimes = trip.StopTimes
                .OrderBy(s => s.StopOrder)
                .Select(s => (s.StopId, s.ExpectedTime))
                .ToList();

            var overlay = DisruptionOverlayService.ComputeOverlay(
                trip.LineId,
                trip.TripTemplateId,
                date,
                rawStopTimes,
                activeDisruptions);

            var projectedStops = trip.StopTimes
                .OrderBy(s => s.StopOrder)
                .Select(s => new TripStopTimeDto(
                    s.StopId,
                    s.StopCode,
                    s.StopName,
                    s.StopOrder,
                    s.ExpectedTime,
                    DisruptionOverlayService.ApplyDelay(s.ExpectedTime, overlay.EffectiveDelayMinutes),
                    overlay.SkippedStopIds.Contains(s.StopId)))
                .ToList();

            var badges = overlay.ActiveDisruptions
                .Select(d => new DisruptionBadgeDto(
                    d.Id,
                    d.Type.ToString(),
                    d.Scope.ToString(),
                    d.DelayMinutes,
                    d.Description))
                .ToList();

            var occupancyLevel = OccupancyLevelCalculator.Calculate(trip.CurrentOccupancy, trip.EffectiveCapacity).ToString();

            return new ScheduledTripDetailDto(
                trip.TripTemplateId,
                trip.LineId,
                trip.LineCode,
                trip.LineName,
                date,
                serviceDayType,
                overlay.IsCancelled,
                overlay.EffectiveDelayMinutes,
                occupancyLevel,
                projectedStops,
                badges);
        }
    }
}
