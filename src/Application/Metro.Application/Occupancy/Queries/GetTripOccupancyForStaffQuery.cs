using FluentValidation;
using Metro.Application.Messaging;
using Metro.Application.Network.Repositories;
using Metro.Application.Results;
using Metro.Domain.Occupancy.Services;
using Metro.Domain.Validations.Repositories;

namespace Metro.Application.Occupancy.Queries
{
    public sealed record StaffTripOccupancyDto(
        Guid TripTemplateId,
        Guid LineId,
        DateOnly Date,
        int Capacity,
        int Occupancy,
        int AvailableCapacity,
        string Level);

    public sealed class GetTripOccupancyForStaffQuery : IQuery<ApiResult<StaffTripOccupancyDto>>
    {
        public Guid TripTemplateId { get; set; }
        public DateOnly Date { get; set; }
    }

    public sealed class GetTripOccupancyForStaffQueryValidator : AbstractValidator<GetTripOccupancyForStaffQuery>
    {
        public GetTripOccupancyForStaffQueryValidator()
        {
            RuleFor(x => x.TripTemplateId).NotEmpty().WithMessage("TripTemplateId is required.");
            RuleFor(x => x.Date).NotEqual(default(DateOnly)).WithMessage("Date is required.");
        }
    }

    public sealed class GetTripOccupancyForStaffHandler : IQueryHandler<GetTripOccupancyForStaffQuery, ApiResult<StaffTripOccupancyDto>>
    {
        private readonly INetworkQueryRepository _networkQueryRepository;
        private readonly IValidationRepository _validationRepository;

        public GetTripOccupancyForStaffHandler(
            INetworkQueryRepository networkQueryRepository,
            IValidationRepository validationRepository)
        {
            _networkQueryRepository = networkQueryRepository;
            _validationRepository = validationRepository;
        }

        public async Task<ApiResult<StaffTripOccupancyDto>> Handle(
            GetTripOccupancyForStaffQuery request,
            CancellationToken cancellationToken)
        {
            var trip = await _networkQueryRepository.GetTripValidationContextAsync(
                request.TripTemplateId,
                request.Date,
                cancellationToken);

            if (trip is null)
            {
                return ApiResult<StaffTripOccupancyDto>.NotFound("Scheduled trip not found.");
            }

            var occupancy = await _validationRepository.GetTripOccupancyCountAsync(
                request.TripTemplateId,
                request.Date,
                cancellationToken);

            var available = OccupancyLevelCalculator.CalculateAvailableCapacity(trip.EffectiveCapacity, occupancy);
            var level = OccupancyLevelCalculator.Calculate(occupancy, trip.EffectiveCapacity).ToString();

            return ApiResult<StaffTripOccupancyDto>.Ok(new StaffTripOccupancyDto(
                request.TripTemplateId,
                trip.LineId,
                request.Date,
                trip.EffectiveCapacity,
                occupancy,
                available,
                level));
        }
    }
}
