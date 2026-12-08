using Metro.Domain.Network.Entities;

namespace Metro.Domain.Network.Repositories
{
    public interface IStopRepository
    {
        Task CreateAsync(Stop stop, CancellationToken cancellationToken = default);
        Task<Stop?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
        Task<Stop?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<Stop>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default);
        Task UpdateAsync(Stop stop, CancellationToken cancellationToken = default);
    }
}
