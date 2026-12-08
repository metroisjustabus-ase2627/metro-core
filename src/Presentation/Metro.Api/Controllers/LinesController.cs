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
    [Route("api/v1/lines")]
    [ApiExplorerSettings(GroupName = "ApiV1")]
    public class LinesController : ApiController
    {
        private readonly IMediator _mediator;

        public LinesController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<ObjectResult> List(CancellationToken cancellationToken)
            => FromResult(await _mediator.Send(new ListLinesQuery(), cancellationToken));

        [HttpGet("{lineId:guid}/trips")]
        [AllowAnonymous]
        public async Task<ObjectResult> GetTrips(Guid lineId, [FromQuery] string? date, CancellationToken cancellationToken)
        {
            if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", out var parsedDate))
            {
                return FromResult(ApiResult<IReadOnlyList<ScheduledTripDetailDto>>.BadRequest("Query parameter 'date' is required in yyyy-MM-dd format."));
            }

            return FromResult(await _mediator.Send(new GetLineTripsByDateQuery
            {
                LineId = lineId,
                Date = parsedDate
            }, cancellationToken));
        }

        [HttpPost]
        [Authorize("Staff")]
        public async Task<ObjectResult> Create([FromBody] CreateLineCommand command, CancellationToken cancellationToken)
            => FromResult(await _mediator.Send(command, cancellationToken));

        [HttpPut("{id:guid}")]
        [Authorize("Staff")]
        public async Task<ObjectResult> Update(Guid id, [FromBody] UpdateLineCommand command, CancellationToken cancellationToken)
        {
            command.Id = id;
            return FromResult(await _mediator.Send(command, cancellationToken));
        }

        [HttpDelete("{id:guid}")]
        [Authorize("Staff")]
        public async Task<ObjectResult> Deactivate(Guid id, CancellationToken cancellationToken)
            => FromResult(await _mediator.Send(new DeactivateLineCommand { Id = id }, cancellationToken));

        [HttpPut("{lineId:guid}/schedules")]
        [Authorize("Staff")]
        public async Task<ObjectResult> UpsertSchedule(Guid lineId, [FromBody] UpsertScheduleCommand command, CancellationToken cancellationToken)
        {
            command.LineId = lineId;
            return FromResult(await _mediator.Send(command, cancellationToken));
        }
    }
}
