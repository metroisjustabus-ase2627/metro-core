using FluentValidation;
using Metro.Application.Messaging;
using Metro.Application.Results;
using Metro.Application.Validations.ViewModels;

namespace Metro.Application.Validations.Commands
{
    public sealed class ValidateTicketCommand : ICommand<ApiResult<ValidationResultDto>>
    {
        public Guid TicketId { get; set; }
        public Guid TripTemplateId { get; set; }
        public DateOnly TripDate { get; set; }
        public DateTime TimestampUtc { get; set; }
    }

    public sealed class ValidateTicketCommandValidator : AbstractValidator<ValidateTicketCommand>
    {
        public ValidateTicketCommandValidator()
        {
            RuleFor(x => x.TicketId).NotEmpty().WithMessage("TicketId is required.");
            RuleFor(x => x.TripTemplateId).NotEmpty().WithMessage("TripTemplateId is required.");
            RuleFor(x => x.TripDate).NotEqual(default(DateOnly)).WithMessage("TripDate is required.");
            RuleFor(x => x.TimestampUtc).NotEqual(default(DateTime)).WithMessage("TimestampUtc is required.");
        }
    }
}
