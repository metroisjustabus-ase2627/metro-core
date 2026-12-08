using Metro.Domain.Tickets.Entities;

namespace Metro.Domain.Tickets.Repositories
{
    public interface ITicketTypeRepository
    {
        Task CreateAsync(TicketType ticketType, CancellationToken cancellationToken = default);
        Task<TicketType?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
        Task UpdateAsync(TicketType ticketType, CancellationToken cancellationToken = default);
    }
}
