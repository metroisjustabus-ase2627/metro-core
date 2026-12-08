using Metro.Domain.Disruptions.Entities;

namespace Metro.Domain.Disruptions.Repositories
{
    public interface IDisruptionRepository
    {
        Task CreateAsync(Disruption disruption, CancellationToken cancellationToken = default);
        Task<Disruption?> GetByIdWithStopsAsync(Guid id, CancellationToken cancellationToken = default);
        Task UpdateAsync(Disruption disruption, CancellationToken cancellationToken = default);
    }
}
