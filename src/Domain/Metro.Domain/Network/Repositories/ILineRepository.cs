using Metro.Domain.Network.Entities;

namespace Metro.Domain.Network.Repositories
{
    public interface ILineRepository
    {
        Task CreateAsync(Line line, CancellationToken cancellationToken = default);
        Task<Line?> GetByIdWithStopsAsync(Guid id, CancellationToken cancellationToken = default);
        Task<Line?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<Line>> GetActiveLinesContainingStopAsync(Guid stopId, CancellationToken cancellationToken = default);
        Task UpdateAsync(Line line, CancellationToken cancellationToken = default);
    }
}
