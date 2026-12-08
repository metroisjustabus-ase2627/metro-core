using FluentValidation;
using Metro.Application.Network.Commands;
using Metro.Application.Network.Queries;

namespace Metro.Application.Network.Validators
{
    public sealed class CreateStopCommandValidator : AbstractValidator<CreateStopCommand>
    {
        public CreateStopCommandValidator()
        {
            RuleFor(x => x.Code)
                .NotEmpty().WithMessage("Stop code is required.")
                .MaximumLength(32).WithMessage("Stop code must be at most 32 characters.");

            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Stop name is required.")
                .MaximumLength(150).WithMessage("Stop name must be at most 150 characters.");
        }
    }

    public sealed class UpdateStopCommandValidator : AbstractValidator<UpdateStopCommand>
    {
        public UpdateStopCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty().WithMessage("Stop id is required.");
            RuleFor(x => x.Code)
                .NotEmpty().WithMessage("Stop code is required.")
                .MaximumLength(32).WithMessage("Stop code must be at most 32 characters.");
            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Stop name is required.")
                .MaximumLength(150).WithMessage("Stop name must be at most 150 characters.");
        }
    }

    public sealed class DeactivateStopCommandValidator : AbstractValidator<DeactivateStopCommand>
    {
        public DeactivateStopCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty().WithMessage("Stop id is required.");
        }
    }

    public sealed class CreateLineCommandValidator : AbstractValidator<CreateLineCommand>
    {
        public CreateLineCommandValidator()
        {
            RuleFor(x => x.Code)
                .NotEmpty().WithMessage("Line code is required.")
                .MaximumLength(32).WithMessage("Line code must be at most 32 characters.");

            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Line name is required.")
                .MaximumLength(150).WithMessage("Line name must be at most 150 characters.");

            RuleFor(x => x.DefaultCapacity)
                .GreaterThan(0).WithMessage("DefaultCapacity must be greater than zero.");

            RuleFor(x => x.StopIds)
                .NotNull().WithMessage("StopIds are required.")
                .Must(stops => stops is not null && stops.Count >= 2)
                .WithMessage("StopIds must contain at least two stops.")
                .Must(stops => stops is not null && stops.All(id => id != Guid.Empty))
                .WithMessage("StopIds cannot contain empty identifiers.")
                .Must(stops => stops is not null && stops.Distinct().Count() == stops.Count)
                .WithMessage("StopIds cannot contain duplicate stops.");
        }
    }

    public sealed class UpdateLineCommandValidator : AbstractValidator<UpdateLineCommand>
    {
        public UpdateLineCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty().WithMessage("Line id is required.");
            RuleFor(x => x.Code)
                .NotEmpty().WithMessage("Line code is required.")
                .MaximumLength(32).WithMessage("Line code must be at most 32 characters.");

            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Line name is required.")
                .MaximumLength(150).WithMessage("Line name must be at most 150 characters.");

            RuleFor(x => x.DefaultCapacity)
                .GreaterThan(0).WithMessage("DefaultCapacity must be greater than zero.");

            RuleFor(x => x.StopIds)
                .NotNull().WithMessage("StopIds are required.")
                .Must(stops => stops is not null && stops.Count >= 2)
                .WithMessage("StopIds must contain at least two stops.")
                .Must(stops => stops is not null && stops.All(id => id != Guid.Empty))
                .WithMessage("StopIds cannot contain empty identifiers.")
                .Must(stops => stops is not null && stops.Distinct().Count() == stops.Count)
                .WithMessage("StopIds cannot contain duplicate stops.");
        }
    }

    public sealed class DeactivateLineCommandValidator : AbstractValidator<DeactivateLineCommand>
    {
        public DeactivateLineCommandValidator()
        {
            RuleFor(x => x.Id).NotEmpty().WithMessage("Line id is required.");
        }
    }

    public sealed class UpsertScheduleCommandValidator : AbstractValidator<UpsertScheduleCommand>
    {
        public UpsertScheduleCommandValidator()
        {
            RuleFor(x => x.LineId).NotEmpty().WithMessage("LineId is required.");
            RuleFor(x => x.ServiceDayType).IsInEnum().WithMessage("ServiceDayType is invalid.");
            RuleFor(x => x.Trips)
                .NotEmpty().WithMessage("Trips must contain at least one scheduled trip.");

            RuleForEach(x => x.Trips).ChildRules(trip =>
            {
                trip.RuleFor(t => t.CapacityOverride)
                    .GreaterThan(0)
                    .When(t => t.CapacityOverride.HasValue)
                    .WithMessage("CapacityOverride must be greater than zero.");

                trip.RuleFor(t => t.StopTimes)
                    .Must(st => st is not null && st.Count >= 2)
                    .WithMessage("StopTimes must contain at least two stops.")
                    .Must(HaveStrictlyIncreasingTimes)
                    .WithMessage("StopTimes must strictly increase along the line.");
            });
        }

        private static bool HaveStrictlyIncreasingTimes(List<TripStopTimeInput>? stopTimes)
        {
            if (stopTimes is null || stopTimes.Count < 2)
            {
                return false;
            }

            for (var i = 1; i < stopTimes.Count; i++)
            {
                if (stopTimes[i].ExpectedTime <= stopTimes[i - 1].ExpectedTime)
                {
                    return false;
                }
            }

            return true;
        }
    }

    public sealed class UpdateTripCapacityCommandValidator : AbstractValidator<UpdateTripCapacityCommand>
    {
        public UpdateTripCapacityCommandValidator()
        {
            RuleFor(x => x.TripTemplateId).NotEmpty().WithMessage("TripTemplateId is required.");
            RuleFor(x => x.CapacityOverride)
                .GreaterThan(0)
                .When(x => x.CapacityOverride.HasValue)
                .WithMessage("CapacityOverride must be greater than zero.");
        }
    }

    public sealed class GetLineTripsByDateQueryValidator : AbstractValidator<GetLineTripsByDateQuery>
    {
        public GetLineTripsByDateQueryValidator()
        {
            RuleFor(x => x.LineId).NotEmpty().WithMessage("LineId is required.");
            RuleFor(x => x.Date).NotEqual(default(DateOnly)).WithMessage("Date is required.");
        }
    }

    public sealed class GetStopTripsByDateQueryValidator : AbstractValidator<GetStopTripsByDateQuery>
    {
        public GetStopTripsByDateQueryValidator()
        {
            RuleFor(x => x.StopId).NotEmpty().WithMessage("StopId is required.");
            RuleFor(x => x.Date).NotEqual(default(DateOnly)).WithMessage("Date is required.");
        }
    }

    public sealed class GetScheduledTripDetailQueryValidator : AbstractValidator<GetScheduledTripDetailQuery>
    {
        public GetScheduledTripDetailQueryValidator()
        {
            RuleFor(x => x.TripTemplateId).NotEmpty().WithMessage("TripTemplateId is required.");
            RuleFor(x => x.Date).NotEqual(default(DateOnly)).WithMessage("Date is required.");
        }
    }
}
