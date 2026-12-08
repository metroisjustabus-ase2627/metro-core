using MediatR;
using Metro.Application.Disruptions.Repositories;
using Metro.Application.History;
using Metro.Application.Results;
using Metro.Application.Tickets.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Metro.Api.Controllers
{
    [ApiController]
    [Route("api/v1/staff/history")]
    [ApiExplorerSettings(GroupName = "ApiV1")]
    [Authorize("Staff")]
    public class HistoryController : ApiController
    {
        private readonly IMediator _mediator;

        public HistoryController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet("validations")]
        public async Task<ObjectResult> GetValidationReport(
            [FromQuery] string? from,
            [FromQuery] string? to,
            [FromQuery] Guid? lineId,
            [FromQuery] Guid? tripTemplateId,
            [FromQuery] Guid? ticketTypeId,
            CancellationToken cancellationToken)
        {
            if (!DateOnly.TryParseExact(from, "yyyy-MM-dd", out var fromDate)
                || !DateOnly.TryParseExact(to, "yyyy-MM-dd", out var toDate))
            {
                return FromResult(ApiResult<ValidationReportDto>.BadRequest("Query parameters 'from' and 'to' are required in yyyy-MM-dd format."));
            }

            return FromResult(await _mediator.Send(new GetValidationReportQuery
            {
                From = fromDate,
                To = toDate,
                LineId = lineId,
                TripTemplateId = tripTemplateId,
                TicketTypeId = ticketTypeId
            }, cancellationToken));
        }

        [HttpGet("disruptions")]
        public async Task<ObjectResult> GetDisruptionHistory(
            [FromQuery] string? from,
            [FromQuery] string? to,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            if (!DateOnly.TryParseExact(from, "yyyy-MM-dd", out var fromDate)
                || !DateOnly.TryParseExact(to, "yyyy-MM-dd", out var toDate))
            {
                return FromResult(ApiResult<PagedResultDto<DisruptionViewModel>>.BadRequest("Query parameters 'from' and 'to' are required in yyyy-MM-dd format."));
            }

            return FromResult(await _mediator.Send(new GetDisruptionHistoryQuery
            {
                From = fromDate,
                To = toDate,
                Page = page,
                PageSize = pageSize
            }, cancellationToken));
        }

        [HttpGet("tickets")]
        public async Task<ObjectResult> GetTicketHistory(
            [FromQuery] string? from,
            [FromQuery] string? to,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            if (!DateOnly.TryParseExact(from, "yyyy-MM-dd", out var fromDate)
                || !DateOnly.TryParseExact(to, "yyyy-MM-dd", out var toDate))
            {
                return FromResult(ApiResult<PagedResultDto<TicketDto>>.BadRequest("Query parameters 'from' and 'to' are required in yyyy-MM-dd format."));
            }

            return FromResult(await _mediator.Send(new GetTicketIssuanceHistoryQuery
            {
                From = fromDate,
                To = toDate,
                Page = page,
                PageSize = pageSize
            }, cancellationToken));
        }
    }
}
