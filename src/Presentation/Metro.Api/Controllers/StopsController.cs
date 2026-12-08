using MediatR;
using Metro.Application.Network.Commands;
using Metro.Application.Network.Queries;
using Metro.Application.Network.ViewModels;
using Metro.Application.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Metro.Api.Controllers
{
    [ApiController]
    [Route("api/v1/stops")]
    [ApiExplorerSettings(GroupName = "ApiV1")]
    public class StopsController : ApiController
    {
        private readonly IMediator _mediator;

        public StopsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<ObjectResult> List(CancellationToken cancellationToken)
            => FromResult(await _mediator.Send(new ListStopsQuery(), cancellationToken));

        [HttpGet("{stopId:guid}/trips")]
        [AllowAnonymous]
        public async Task<ObjectResult> GetTrips(Guid stopId, [FromQuery] string? date, CancellationToken cancellationToken)
        {
            if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", out var parsedDate))
            {
                return FromResult(ApiResult<IReadOnlyList<StopTripDto>>.BadRequest("Query parameter 'date' is required in yyyy-MM-dd format."));
            }

            return FromResult(await _mediator.Send(new GetStopTripsByDateQuery
            {
                StopId = stopId,
                Date = parsedDate
            }, cancellationToken));
        }

        [HttpPost]
        [Authorize("Staff")]
        public async Task<ObjectResult> Create([FromBody] CreateStopCommand command, CancellationToken cancellationToken)
            => FromResult(await _mediator.Send(command, cancellationToken));

        [HttpPut("{id:guid}")]
        [Authorize("Staff")]
        public async Task<ObjectResult> Update(Guid id, [FromBody] UpdateStopCommand command, CancellationToken cancellationToken)
        {
            command.Id = id;
            return FromResult(await _mediator.Send(command, cancellationToken));
        }

        [HttpDelete("{id:guid}")]
        [Authorize("Staff")]
        public async Task<ObjectResult> Deactivate(Guid id, CancellationToken cancellationToken)
            => FromResult(await _mediator.Send(new DeactivateStopCommand { Id = id }, cancellationToken));
    }
}
