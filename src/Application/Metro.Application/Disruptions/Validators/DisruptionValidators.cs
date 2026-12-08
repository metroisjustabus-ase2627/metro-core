using FluentValidation;
using Metro.Application.Disruptions.Commands;
using Metro.Domain.Disruptions.Enums;

namespace Metro.Application.Disruptions.Validators
{
    public sealed class CreateDisruptionCommandValidator : AbstractValidator<CreateDisruptionCommand>
    {
        public CreateDisruptionCommandValidator()
        {
            RuleFor(x => x.Type).IsInEnum().WithMessage("Disruption type is invalid.");
            RuleFor(x => x.Scope).IsInEnum().WithMessage("Disruption scope is invalid.");
            RuleFor(x => x.Description)
                .NotEmpty().WithMessage("Description is required.")
                .MaximumLength(1000).WithMessage("Description must be at most 1000 characters.");

            RuleFor(x => x.EndsAtUtc)
                .GreaterThan(x => x.StartsAtUtc)
                .WithMessage("EndsAtUtc must be after StartsAtUtc.");

            RuleFor(x => x.DelayMinutes)
                .NotNull().GreaterThan(0)
                .When(x => x.Type == DisruptionType.Delay)
                .WithMessage("DelayMinutes must be greater than zero when Type is Delay.");

            RuleFor(x => x.DelayMinutes)
                .Null()
                .When(x => x.Type != DisruptionType.Delay)
                .WithMessage("DelayMinutes must be null when Type is not Delay.");

            RuleFor(x => x.TargetLineId)
                .NotEmpty()
                .When(x => x.Scope == DisruptionScope.Line || x.Scope == DisruptionScope.PeriodOnLine)
                .WithMessage("TargetLineId is required for Line or PeriodOnLine scope.");

            RuleFor(x => x.AffectedStopIds)
                .Must(s => s is not null && s.Count > 0 && s.All(id => id != Guid.Empty))
                .When(x => x.Scope == DisruptionScope.Stop || x.Type == DisruptionType.Diversion)
                .WithMessage("At least one valid AffectedStopId is required for Stop scope or Diversion type.");

            RuleFor(x => x.TargetTripTemplateId)
                .NotEmpty()
                .When(x => x.Scope == DisruptionScope.Trip)
                .WithMessage("TargetTripTemplateId is required for Trip scope.");

            RuleFor(x => x.TargetDate)
                .NotNull()
                .When(x => x.Scope == DisruptionScope.Trip)
                .WithMessage("TargetDate is required for Trip scope.");
        }
    }

    public sealed class UpdateDisruptionCommandValidator : AbstractValidator<UpdateDisruptionCommand>
    {
        public UpdateDisruptionCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty().WithMessage("Disruption id is required.");
            RuleFor(x => x.Type).IsInEnum().WithMessage("Disruption type is invalid.");
            RuleFor(x => x.Scope).IsInEnum().WithMessage("Disruption scope is invalid.");
            RuleFor(x => x.Description)
                .NotEmpty().WithMessage("Description is required.")
                .MaximumLength(1000).WithMessage("Description must be at most 1000 characters.");

            RuleFor(x => x.EndsAtUtc)
                .GreaterThan(x => x.StartsAtUtc)
                .WithMessage("EndsAtUtc must be after StartsAtUtc.");

            RuleFor(x => x.DelayMinutes)
                .NotNull().GreaterThan(0)
                .When(x => x.Type == DisruptionType.Delay)
                .WithMessage("DelayMinutes must be greater than zero when Type is Delay.");

            RuleFor(x => x.DelayMinutes)
                .Null()
                .When(x => x.Type != DisruptionType.Delay)
                .WithMessage("DelayMinutes must be null when Type is not Delay.");

            RuleFor(x => x.TargetLineId)
                .NotEmpty()
                .When(x => x.Scope == DisruptionScope.Line || x.Scope == DisruptionScope.PeriodOnLine)
                .WithMessage("TargetLineId is required for Line or PeriodOnLine scope.");

            RuleFor(x => x.AffectedStopIds)
                .Must(s => s is not null && s.Count > 0 && s.All(id => id != Guid.Empty))
                .When(x => x.Scope == DisruptionScope.Stop || x.Type == DisruptionType.Diversion)
                .WithMessage("At least one valid AffectedStopId is required for Stop scope or Diversion type.");

            RuleFor(x => x.TargetTripTemplateId)
                .NotEmpty()
                .When(x => x.Scope == DisruptionScope.Trip)
                .WithMessage("TargetTripTemplateId is required for Trip scope.");

            RuleFor(x => x.TargetDate)
                .NotNull()
                .When(x => x.Scope == DisruptionScope.Trip)
                .WithMessage("TargetDate is required for Trip scope.");
        }
    }

    public sealed class CloseDisruptionCommandValidator : AbstractValidator<CloseDisruptionCommand>
    {
        public CloseDisruptionCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty().WithMessage("Disruption id is required.");
        }
    }
}
