namespace Metro.Application.Network.ViewModels
{
    public sealed record StopDto(
        Guid Id,
        string Code,
        string Name,
        bool IsActive);

    public sealed record OrderedStopDto(
        Guid StopId,
        string Code,
        string Name,
        int OrderIndex);

    public sealed record LineDto(
        Guid Id,
        string Code,
        string Name,
        int DefaultCapacity,
        bool IsActive,
        IReadOnlyList<OrderedStopDto> Stops);

    public sealed record TripStopTimeDto(
        Guid StopId,
        string StopCode,
        string StopName,
        int StopOrder,
        TimeOnly ScheduledTime,
        TimeOnly ExpectedTime,
        bool IsSkipped);

    public sealed record DisruptionBadgeDto(
        Guid Id,
        string Type,
        string Scope,
        int? DelayMinutes,
        string Description);

    public sealed record ScheduledTripDetailDto(
        Guid TripTemplateId,
        Guid LineId,
        string LineCode,
        string LineName,
        DateOnly Date,
        string ServiceDayType,
        bool IsCancelled,
        int? EffectiveDelayMinutes,
        string OccupancyLevel,
        IReadOnlyList<TripStopTimeDto> StopTimes,
        IReadOnlyList<DisruptionBadgeDto> ActiveDisruptions);

    public sealed record StopTripDto(
        Guid TripTemplateId,
        Guid LineId,
        string LineCode,
        string LineName,
        DateOnly Date,
        Guid StopId,
        TimeOnly ScheduledTime,
        TimeOnly ExpectedTime,
        bool IsCancelled,
        bool IsSkipped,
        int? EffectiveDelayMinutes,
        string OccupancyLevel,
        IReadOnlyList<DisruptionBadgeDto> ActiveDisruptions);

    public sealed record TripReadModel(
        Guid TripTemplateId,
        Guid LineId,
        string LineCode,
        string LineName,
        int EffectiveCapacity,
        int CurrentOccupancy,
        IReadOnlyList<TripStopReadModel> StopTimes);

    public sealed record TripStopReadModel(
        Guid StopId,
        string StopCode,
        string StopName,
        int StopOrder,
        TimeOnly ExpectedTime);

    public sealed record TripValidationContextDto(
        Guid TripTemplateId,
        Guid LineId,
        int EffectiveCapacity,
        bool IsLineActive,
        IReadOnlyList<(Guid StopId, TimeOnly ExpectedTime)> StopTimes);
}
