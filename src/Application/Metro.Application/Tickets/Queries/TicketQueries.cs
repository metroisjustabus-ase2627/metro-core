using Metro.Application.Messaging;
using Metro.Application.Results;
using Metro.Application.Tickets.ViewModels;

namespace Metro.Application.Tickets.Queries
{
    public sealed class ListTicketTypesQuery : IQuery<ApiResult<IReadOnlyList<TicketTypeDto>>>
    {
        public bool OnSaleOnly { get; set; } = true;
    }

    public sealed class ListMyTicketsQuery : IQuery<ApiResult<IReadOnlyList<TicketDto>>>
    {
        public Guid OwnerUserId { get; set; }
    }

    public sealed class GetTicketByIdQuery : IQuery<ApiResult<TicketDto>>
    {
        public Guid TicketId { get; set; }
        public Guid CallerUserId { get; set; }
        public bool IsStaff { get; set; }
    }
}
