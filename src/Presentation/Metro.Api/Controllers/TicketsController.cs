using System.Security.Claims;
using MediatR;
using Metro.Application.Results;
using Metro.Application.Tickets.Commands;
using Metro.Application.Tickets.Queries;
using Metro.Application.Tickets.ViewModels;
using Metro.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Metro.Api.Controllers
{
    public sealed class AcquireTicketRequest
    {
        public Guid TicketTypeId { get; set; }
    }

    [ApiController]
    [Route("api/v1/tickets")]
    [ApiExplorerSettings(GroupName = "ApiV1")]
    public class TicketsController : ApiController
    {
        private readonly IMediator _mediator;

        public TicketsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpPost("acquire")]
        [Authorize("Passenger")]
        public async Task<ObjectResult> Acquire(
            [FromBody] AcquireTicketRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            CancellationToken cancellationToken)
        {
            var userId = GetCallerUserId();
            if (!userId.HasValue)
            {
                return FromResult(ApiResult<TicketDto>.Unauthorized());
            }

            return FromResult(await _mediator.Send(new AcquireTicketCommand
            {
                TicketTypeId = request.TicketTypeId,
                OwnerUserId = userId.Value,
                IdempotencyKey = idempotencyKey ?? string.Empty
            }, cancellationToken));
        }

        [HttpGet("mine")]
        [Authorize("Passenger")]
        public async Task<ObjectResult> Mine(CancellationToken cancellationToken)
        {
            var userId = GetCallerUserId();
            if (!userId.HasValue)
            {
                return FromResult(ApiResult<IReadOnlyList<TicketDto>>.Unauthorized());
            }

            return FromResult(await _mediator.Send(new ListMyTicketsQuery
            {
                OwnerUserId = userId.Value
            }, cancellationToken));
        }

        [HttpGet("{id:guid}")]
        [Authorize("Authenticated")]
        public async Task<ObjectResult> GetById(Guid id, CancellationToken cancellationToken)
        {
            var userId = GetCallerUserId();
            if (!userId.HasValue)
            {
                return FromResult(ApiResult<TicketDto>.Unauthorized());
            }

            return FromResult(await _mediator.Send(new GetTicketByIdQuery
            {
                TicketId = id,
                CallerUserId = userId.Value,
                IsStaff = User.IsInRole(UserRoles.Staff)
            }, cancellationToken));
        }

        private Guid? GetCallerUserId()
        {
            var idValue = User.FindFirstValue(ClaimTypes.Name);
            return Guid.TryParse(idValue, out var id) ? id : null;
        }
    }
}
