using Metro.Domain.Disruptions.Services;

namespace Metro.Application.Disruptions.Repositories
{
    public sealed record DisruptionViewModel(
        Guid Id,
        string Type,
        string Scope,
        Guid? TargetLineId,
        Guid? TargetTripTemplateId,
        DateOnly? TargetDate,
        DateTime StartsAtUtc,
        DateTime EndsAtUtc,
        int? DelayMinutes,
        string Description,
        string Status,
        DateTime CreatedAtUtc,
        DateTime? ClosedAtUtc,
        IReadOnlyList<Guid> AffectedStopIds);

    public interface IDisruptionQueryRepository
    {
        Task<IReadOnlyList<DisruptionViewModel>> ListActiveAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ActiveDisruptionSnapshot>> GetActiveSnapshotsAsync(CancellationToken cancellationToken = default);
        Task<bool> IsTripCancelledAsync(Guid lineId, Guid tripTemplateId, DateOnly tripDate, IReadOnlyList<(Guid StopId, TimeOnly ExpectedTime)> stopTimes, CancellationToken cancellationToken = default);
    }
}
