using Metro.Application.Network.ViewModels;
using Metro.Domain.Network.Enums;

namespace Metro.Application.Network.Repositories
{
    public interface INetworkQueryRepository
    {
        Task<IReadOnlyList<StopDto>> ListActiveStopsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LineDto>> ListActiveLinesWithStopsAsync(CancellationToken cancellationToken = default);
        Task<LineDto?> GetActiveLineAsync(Guid lineId, CancellationToken cancellationToken = default);
        Task<StopDto?> GetActiveStopAsync(Guid stopId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<TripReadModel>> GetLineTripsForDateAsync(Guid lineId, ServiceDayType serviceDayType, DateOnly date, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<TripReadModel>> GetStopTripsForDateAsync(Guid stopId, ServiceDayType serviceDayType, DateOnly date, CancellationToken cancellationToken = default);
        Task<TripReadModel?> GetTripReadModelAsync(Guid tripTemplateId, DateOnly date, CancellationToken cancellationToken = default);
        Task<TripValidationContextDto?> GetTripValidationContextAsync(Guid tripTemplateId, DateOnly date, CancellationToken cancellationToken = default);
    }
}
