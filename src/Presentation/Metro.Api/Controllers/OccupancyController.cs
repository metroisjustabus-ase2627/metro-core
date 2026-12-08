using MediatR;
using Metro.Application.Occupancy.Queries;
using Metro.Application.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Metro.Api.Controllers
{
    [ApiController]
    [Route("api/v1/staff/trips")]
    [ApiExplorerSettings(GroupName = "ApiV1")]
    public class OccupancyController : ApiController
    {
        private readonly IMediator _mediator;

        public OccupancyController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet("{tripTemplateId:guid}/{date}/occupancy")]
        [Authorize("Staff")]
        public async Task<ObjectResult> GetTripOccupancy(Guid tripTemplateId, string date, CancellationToken cancellationToken)
        {
            if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", out var parsedDate))
            {
                return FromResult(ApiResult<StaffTripOccupancyDto>.BadRequest("Route parameter 'date' must be in yyyy-MM-dd format."));
            }

            return FromResult(await _mediator.Send(new GetTripOccupancyForStaffQuery
            {
                TripTemplateId = tripTemplateId,
                Date = parsedDate
            }, cancellationToken));
        }
    }
}
