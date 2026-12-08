using FluentValidation;
using Metro.Application.Tickets.Commands;

namespace Metro.Application.Tickets.Validators
{
    public sealed class CreateTicketTypeCommandValidator : AbstractValidator<CreateTicketTypeCommand>
    {
        public CreateTicketTypeCommandValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Ticket type name is required.")
                .MaximumLength(150).WithMessage("Ticket type name must be at most 150 characters.");

            RuleFor(x => x.Price)
                .GreaterThan(0).WithMessage("Price must be greater than zero.");

            RuleFor(x => x.ValidityDurationMinutes)
                .GreaterThan(0).WithMessage("ValidityDurationMinutes must be greater than zero.");

            RuleFor(x => x.ConditionsOfUse)
                .MaximumLength(1000).WithMessage("ConditionsOfUse must be at most 1000 characters.");

            RuleFor(x => x.PermittedJourneys)
                .GreaterThan(0)
                .When(x => x.PermittedJourneys.HasValue)
                .WithMessage("PermittedJourneys must be greater than zero when specified.");
        }
    }

    public sealed class UpdateTicketTypeCommandValidator : AbstractValidator<UpdateTicketTypeCommand>
    {
        public UpdateTicketTypeCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty().WithMessage("Ticket type id is required.");
            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Ticket type name is required.")
                .MaximumLength(150).WithMessage("Ticket type name must be at most 150 characters.");

            RuleFor(x => x.Price)
                .GreaterThan(0).WithMessage("Price must be greater than zero.");

            RuleFor(x => x.ValidityDurationMinutes)
                .GreaterThan(0).WithMessage("ValidityDurationMinutes must be greater than zero.");

            RuleFor(x => x.ConditionsOfUse)
                .MaximumLength(1000).WithMessage("ConditionsOfUse must be at most 1000 characters.");

            RuleFor(x => x.PermittedJourneys)
                .GreaterThan(0)
                .When(x => x.PermittedJourneys.HasValue)
                .WithMessage("PermittedJourneys must be greater than zero when specified.");
        }
    }

    public sealed class WithdrawTicketTypeCommandValidator : AbstractValidator<WithdrawTicketTypeCommand>
    {
        public WithdrawTicketTypeCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty().WithMessage("Ticket type id is required.");
        }
    }

    public sealed class AcquireTicketCommandValidator : AbstractValidator<AcquireTicketCommand>
    {
        public AcquireTicketCommandValidator()
        {
            RuleFor(x => x.TicketTypeId).NotEmpty().WithMessage("TicketTypeId is required.");
            RuleFor(x => x.OwnerUserId).NotEmpty().WithMessage("OwnerUserId is required.");
            RuleFor(x => x.IdempotencyKey)
                .NotEmpty().WithMessage("Idempotency-Key header is required.")
                .MaximumLength(128).WithMessage("Idempotency-Key must be at most 128 characters.");
        }
    }
}
