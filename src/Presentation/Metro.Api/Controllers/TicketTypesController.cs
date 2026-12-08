using MediatR;
using Metro.Application.Tickets.Commands;
using Metro.Application.Tickets.Queries;
using Metro.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Metro.Api.Controllers
{
    [ApiController]
    [Route("api/v1/ticket-types")]
    [ApiExplorerSettings(GroupName = "ApiV1")]
    public class TicketTypesController : ApiController
    {
        private readonly IMediator _mediator;

        public TicketTypesController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet]
        [Authorize("Authenticated")]
        public async Task<ObjectResult> List([FromQuery] bool includeWithdrawn = false, CancellationToken cancellationToken = default)
        {
            var onSaleOnly = !(includeWithdrawn && User.IsInRole(UserRoles.Staff));
            return FromResult(await _mediator.Send(new ListTicketTypesQuery { OnSaleOnly = onSaleOnly }, cancellationToken));
        }

        [HttpPost]
        [Authorize("Staff")]
        public async Task<ObjectResult> Create([FromBody] CreateTicketTypeCommand command, CancellationToken cancellationToken)
            => FromResult(await _mediator.Send(command, cancellationToken));

        [HttpPut("{id:guid}")]
        [Authorize("Staff")]
        public async Task<ObjectResult> Update(Guid id, [FromBody] UpdateTicketTypeCommand command, CancellationToken cancellationToken)
        {
            command.Id = id;
            return FromResult(await _mediator.Send(command, cancellationToken));
        }

        [HttpPost("{id:guid}/withdraw")]
        [Authorize("Staff")]
        public async Task<ObjectResult> Withdraw(Guid id, CancellationToken cancellationToken)
            => FromResult(await _mediator.Send(new WithdrawTicketTypeCommand { Id = id }, cancellationToken));
    }
}
