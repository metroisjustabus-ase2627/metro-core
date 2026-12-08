using Metro.Domain.Tickets.Entities;

namespace Metro.Domain.Tickets.Repositories
{
    public interface ITicketRepository
    {
        Task CreateAsync(Ticket ticket, CancellationToken cancellationToken = default);
        Task<Ticket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
        Task UpdateAsync(Ticket ticket, CancellationToken cancellationToken = default);
    }
}
