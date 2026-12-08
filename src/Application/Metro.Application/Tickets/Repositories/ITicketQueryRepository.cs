using Metro.Application.Tickets.ViewModels;

namespace Metro.Application.Tickets.Repositories
{
    public interface ITicketQueryRepository
    {
        Task<IReadOnlyList<TicketTypeDto>> ListTicketTypesAsync(bool onSaleOnly, CancellationToken cancellationToken = default);
        Task<TicketDto?> GetByIdempotencyKeyAsync(Guid ownerUserId, string idempotencyKey, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<TicketDto>> ListByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default);
        Task<TicketDto?> GetByIdAsync(Guid ticketId, CancellationToken cancellationToken = default);
    }
}
