using Metro.Application.Messaging;
using Metro.Application.Network.ViewModels;
using Metro.Application.Results;

namespace Metro.Application.Network.Queries
{
    public sealed class ListStopsQuery : IQuery<ApiResult<IReadOnlyList<StopDto>>>
    {
    }

    public sealed class ListLinesQuery : IQuery<ApiResult<IReadOnlyList<LineDto>>>
    {
    }

    public sealed class GetLineTripsByDateQuery : IQuery<ApiResult<IReadOnlyList<ScheduledTripDetailDto>>>
    {
        public Guid LineId { get; set; }
        public DateOnly Date { get; set; }
    }

    public sealed class GetStopTripsByDateQuery : IQuery<ApiResult<IReadOnlyList<StopTripDto>>>
    {
        public Guid StopId { get; set; }
        public DateOnly Date { get; set; }
    }

    public sealed class GetScheduledTripDetailQuery : IQuery<ApiResult<ScheduledTripDetailDto>>
    {
        public Guid TripTemplateId { get; set; }
        public DateOnly Date { get; set; }
    }
}
