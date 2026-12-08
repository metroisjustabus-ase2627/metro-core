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
    [Route("api/v1/trips")]
    [ApiExplorerSettings(GroupName = "ApiV1")]
    public class TripsController : ApiController
    {
        private readonly IMediator _mediator;

        public TripsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet("{tripTemplateId:guid}/{date}")]
        [AllowAnonymous]
        public async Task<ObjectResult> GetDetail(Guid tripTemplateId, string date, CancellationToken cancellationToken)
        {
            if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", out var parsedDate))
            {
                return FromResult(ApiResult<ScheduledTripDetailDto>.BadRequest("Route parameter 'date' must be in yyyy-MM-dd format."));
            }

            return FromResult(await _mediator.Send(new GetScheduledTripDetailQuery
            {
                TripTemplateId = tripTemplateId,
                Date = parsedDate
            }, cancellationToken));
        }

        [HttpPut("{tripTemplateId:guid}/capacity")]
        [Authorize("Staff")]
        public async Task<ObjectResult> UpdateCapacity(Guid tripTemplateId, [FromBody] UpdateTripCapacityCommand command, CancellationToken cancellationToken)
        {
            command.TripTemplateId = tripTemplateId;
            return FromResult(await _mediator.Send(command, cancellationToken));
        }
    }
}
