using Metro.Application.Messaging;
using Metro.Application.Results;
using Metro.Domain.Disruptions.Enums;

namespace Metro.Application.Disruptions.Commands
{
    public sealed class CreateDisruptionCommand : ICommand<ApiResult<CreatedId>>
    {
        public DisruptionType Type { get; set; }
        public DisruptionScope Scope { get; set; }
        public Guid? TargetLineId { get; set; }
        public Guid? TargetTripTemplateId { get; set; }
        public DateOnly? TargetDate { get; set; }
        public DateTime StartsAtUtc { get; set; }
        public DateTime EndsAtUtc { get; set; }
        public int? DelayMinutes { get; set; }
        public string Description { get; set; } = string.Empty;
        public List<Guid> AffectedStopIds { get; set; } = [];
    }

    public sealed class UpdateDisruptionCommand : ICommand<ApiResult<object?>>
    {
        public Guid Id { get; set; }
        public DisruptionType Type { get; set; }
        public DisruptionScope Scope { get; set; }
        public Guid? TargetLineId { get; set; }
        public Guid? TargetTripTemplateId { get; set; }
        public DateOnly? TargetDate { get; set; }
        public DateTime StartsAtUtc { get; set; }
        public DateTime EndsAtUtc { get; set; }
        public int? DelayMinutes { get; set; }
        public string Description { get; set; } = string.Empty;
        public List<Guid> AffectedStopIds { get; set; } = [];
    }

    public sealed class CloseDisruptionCommand : ICommand<ApiResult<object?>>
    {
        public Guid Id { get; set; }
    }
}
