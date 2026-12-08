using MediatR;
using Metro.Application.Disruptions.Commands;
using Metro.Application.Disruptions.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Metro.Api.Controllers
{
    [ApiController]
    [Route("api/v1/disruptions")]
    [ApiExplorerSettings(GroupName = "ApiV1")]
    public class DisruptionsController : ApiController
    {
        private readonly IMediator _mediator;

        public DisruptionsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet("active")]
        [AllowAnonymous]
        public async Task<ObjectResult> ListActive(CancellationToken cancellationToken)
            => FromResult(await _mediator.Send(new ListActiveDisruptionsQuery(), cancellationToken));

        [HttpPost]
        [Authorize("Staff")]
        public async Task<ObjectResult> Create([FromBody] CreateDisruptionCommand command, CancellationToken cancellationToken)
            => FromResult(await _mediator.Send(command, cancellationToken));

        [HttpPut("{id:guid}")]
        [Authorize("Staff")]
        public async Task<ObjectResult> Update(Guid id, [FromBody] UpdateDisruptionCommand command, CancellationToken cancellationToken)
        {
            command.Id = id;
            return FromResult(await _mediator.Send(command, cancellationToken));
        }

        [HttpPost("{id:guid}/close")]
        [Authorize("Staff")]
        public async Task<ObjectResult> Close(Guid id, CancellationToken cancellationToken)
            => FromResult(await _mediator.Send(new CloseDisruptionCommand { Id = id }, cancellationToken));
    }
}
