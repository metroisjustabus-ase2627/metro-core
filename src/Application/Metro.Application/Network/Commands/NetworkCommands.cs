using Metro.Application.Messaging;
using Metro.Application.Results;
using Metro.Domain.Network.Enums;

namespace Metro.Application.Network.Commands
{
    public sealed class CreateStopCommand : ICommand<ApiResult<CreatedId>>
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }

    public sealed class UpdateStopCommand : ICommand<ApiResult<object?>>
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool? IsActive { get; set; }
    }

    public sealed class DeactivateStopCommand : ICommand<ApiResult<object?>>
    {
        public Guid Id { get; set; }
    }

    public sealed class CreateLineCommand : ICommand<ApiResult<CreatedId>>
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int DefaultCapacity { get; set; }
        public List<Guid> StopIds { get; set; } = [];
    }

    public sealed class UpdateLineCommand : ICommand<ApiResult<object?>>
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int DefaultCapacity { get; set; }
        public List<Guid> StopIds { get; set; } = [];
        public bool? IsActive { get; set; }
    }

    public sealed class DeactivateLineCommand : ICommand<ApiResult<object?>>
    {
        public Guid Id { get; set; }
    }

    public sealed class TripStopTimeInput
    {
        public Guid StopId { get; set; }
        public TimeOnly ExpectedTime { get; set; }
    }

    public sealed class ScheduledTripInput
    {
        public int? CapacityOverride { get; set; }
        public List<TripStopTimeInput> StopTimes { get; set; } = [];
    }

    public sealed class UpsertScheduleCommand : ICommand<ApiResult<CreatedId>>
    {
        public Guid LineId { get; set; }
        public ServiceDayType ServiceDayType { get; set; }
        public DateOnly? EffectiveFrom { get; set; }
        public List<ScheduledTripInput> Trips { get; set; } = [];
    }

    public sealed class UpdateTripCapacityCommand : ICommand<ApiResult<object?>>
    {
        public Guid TripTemplateId { get; set; }
        public int? CapacityOverride { get; set; }
    }
}
