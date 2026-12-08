using Metro.Application.Messaging;
using Metro.Application.Results;
using Metro.Application.Tickets.ViewModels;

namespace Metro.Application.Tickets.Commands
{
    public sealed class CreateTicketTypeCommand : ICommand<ApiResult<CreatedId>>
    {
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int ValidityDurationMinutes { get; set; }
        public string ConditionsOfUse { get; set; } = string.Empty;
        public int? PermittedJourneys { get; set; }
    }

    public sealed class UpdateTicketTypeCommand : ICommand<ApiResult<object?>>
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int ValidityDurationMinutes { get; set; }
        public string ConditionsOfUse { get; set; } = string.Empty;
        public int? PermittedJourneys { get; set; }
        public bool? IsOnSale { get; set; }
    }

    public sealed class WithdrawTicketTypeCommand : ICommand<ApiResult<object?>>
    {
        public Guid Id { get; set; }
    }

    public sealed class AcquireTicketCommand : ICommand<ApiResult<TicketDto>>
    {
        public Guid TicketTypeId { get; set; }
        public Guid OwnerUserId { get; set; }
        public string IdempotencyKey { get; set; } = string.Empty;
    }
}
