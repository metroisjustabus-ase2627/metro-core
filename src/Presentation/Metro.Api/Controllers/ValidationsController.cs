using MediatR;
using Metro.Application.Validations.Commands;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Metro.Api.Controllers
{
    [ApiController]
    [Route("api/v1/validations")]
    [ApiExplorerSettings(GroupName = "ApiV1")]
    public class ValidationsController : ApiController
    {
        private readonly IMediator _mediator;

        public ValidationsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpPost]
        [Authorize("Staff")]
        public async Task<ObjectResult> Validate([FromBody] ValidateTicketCommand command, CancellationToken cancellationToken)
            => FromResult(await _mediator.Send(command, cancellationToken));
    }
}
