using FluentValidation;
using Metro.Application.Disruptions.Repositories;
using Metro.Application.Messaging;
using Metro.Application.Results;
using Metro.Application.Tickets.ViewModels;

namespace Metro.Application.History
{
    public sealed record ValidationReportDto(
        DateOnly From,
        DateOnly To,
        int AcceptedCount,
        int RejectedCount,
        int TotalAttempts,
        IReadOnlyDictionary<string, int> RejectedByReason);

    public sealed record PagedResultDto<T>(
        IReadOnlyList<T> Items,
        int Page,
        int PageSize,
        int TotalCount);

    public interface IHistoryQueryRepository
    {
        Task<ValidationReportDto> GetValidationReportAsync(
            DateOnly from,
            DateOnly to,
            Guid? lineId,
            Guid? tripTemplateId,
            Guid? ticketTypeId,
            CancellationToken cancellationToken = default);

        Task<PagedResultDto<DisruptionViewModel>> GetDisruptionHistoryAsync(
            DateOnly from,
            DateOnly to,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default);

        Task<PagedResultDto<TicketDto>> GetTicketIssuanceHistoryAsync(
            DateOnly from,
            DateOnly to,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default);
    }

    public sealed class GetValidationReportQuery : IQuery<ApiResult<ValidationReportDto>>
    {
        public DateOnly From { get; set; }
        public DateOnly To { get; set; }
        public Guid? LineId { get; set; }
        public Guid? TripTemplateId { get; set; }
        public Guid? TicketTypeId { get; set; }
    }

    public sealed class GetDisruptionHistoryQuery : IQuery<ApiResult<PagedResultDto<DisruptionViewModel>>>
    {
        public DateOnly From { get; set; }
        public DateOnly To { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public sealed class GetTicketIssuanceHistoryQuery : IQuery<ApiResult<PagedResultDto<TicketDto>>>
    {
        public DateOnly From { get; set; }
        public DateOnly To { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public sealed class GetValidationReportQueryValidator : AbstractValidator<GetValidationReportQuery>
    {
        public GetValidationReportQueryValidator()
        {
            RuleFor(x => x.From).NotEqual(default(DateOnly)).WithMessage("From date is required.");
            RuleFor(x => x.To).NotEqual(default(DateOnly)).WithMessage("To date is required.");
            RuleFor(x => x)
                .Must(x => x.From <= x.To)
                .WithMessage("From date must be less than or equal to To date.")
                .Must(x => (x.To.DayNumber - x.From.DayNumber) <= 366)
                .WithMessage("Date range cannot exceed 366 days.");
        }
    }

    public sealed class GetDisruptionHistoryQueryValidator : AbstractValidator<GetDisruptionHistoryQuery>
    {
        public GetDisruptionHistoryQueryValidator()
        {
            RuleFor(x => x.From).NotEqual(default(DateOnly)).WithMessage("From date is required.");
            RuleFor(x => x.To).NotEqual(default(DateOnly)).WithMessage("To date is required.");
            RuleFor(x => x)
                .Must(x => x.From <= x.To)
                .WithMessage("From date must be less than or equal to To date.")
                .Must(x => (x.To.DayNumber - x.From.DayNumber) <= 366)
                .WithMessage("Date range cannot exceed 366 days.");
            RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithMessage("Page must be >= 1.");
            RuleFor(x => x.PageSize).InclusiveBetween(1, 100).WithMessage("PageSize must be between 1 and 100.");
        }
    }

    public sealed class GetTicketIssuanceHistoryQueryValidator : AbstractValidator<GetTicketIssuanceHistoryQuery>
    {
        public GetTicketIssuanceHistoryQueryValidator()
        {
            RuleFor(x => x.From).NotEqual(default(DateOnly)).WithMessage("From date is required.");
            RuleFor(x => x.To).NotEqual(default(DateOnly)).WithMessage("To date is required.");
            RuleFor(x => x)
                .Must(x => x.From <= x.To)
                .WithMessage("From date must be less than or equal to To date.")
                .Must(x => (x.To.DayNumber - x.From.DayNumber) <= 366)
                .WithMessage("Date range cannot exceed 366 days.");
            RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithMessage("Page must be >= 1.");
            RuleFor(x => x.PageSize).InclusiveBetween(1, 100).WithMessage("PageSize must be between 1 and 100.");
        }
    }

    public sealed class GetValidationReportHandler : IQueryHandler<GetValidationReportQuery, ApiResult<ValidationReportDto>>
    {
        private readonly IHistoryQueryRepository _historyQueryRepository;

        public GetValidationReportHandler(IHistoryQueryRepository historyQueryRepository)
        {
            _historyQueryRepository = historyQueryRepository;
        }

        public async Task<ApiResult<ValidationReportDto>> Handle(
            GetValidationReportQuery request,
            CancellationToken cancellationToken)
        {
            var report = await _historyQueryRepository.GetValidationReportAsync(
                request.From,
                request.To,
                request.LineId,
                request.TripTemplateId,
                request.TicketTypeId,
                cancellationToken);

            return ApiResult<ValidationReportDto>.Ok(report);
        }
    }

    public sealed class GetDisruptionHistoryHandler : IQueryHandler<GetDisruptionHistoryQuery, ApiResult<PagedResultDto<DisruptionViewModel>>>
    {
        private readonly IHistoryQueryRepository _historyQueryRepository;

        public GetDisruptionHistoryHandler(IHistoryQueryRepository historyQueryRepository)
        {
            _historyQueryRepository = historyQueryRepository;
        }

        public async Task<ApiResult<PagedResultDto<DisruptionViewModel>>> Handle(
            GetDisruptionHistoryQuery request,
            CancellationToken cancellationToken)
        {
            var result = await _historyQueryRepository.GetDisruptionHistoryAsync(
                request.From,
                request.To,
                request.Page,
                request.PageSize,
                cancellationToken);

            return ApiResult<PagedResultDto<DisruptionViewModel>>.Ok(result);
        }
    }

    public sealed class GetTicketIssuanceHistoryHandler : IQueryHandler<GetTicketIssuanceHistoryQuery, ApiResult<PagedResultDto<TicketDto>>>
    {
        private readonly IHistoryQueryRepository _historyQueryRepository;

        public GetTicketIssuanceHistoryHandler(IHistoryQueryRepository historyQueryRepository)
        {
            _historyQueryRepository = historyQueryRepository;
        }

        public async Task<ApiResult<PagedResultDto<TicketDto>>> Handle(
            GetTicketIssuanceHistoryQuery request,
            CancellationToken cancellationToken)
        {
            var result = await _historyQueryRepository.GetTicketIssuanceHistoryAsync(
                request.From,
                request.To,
                request.Page,
                request.PageSize,
                cancellationToken);

            return ApiResult<PagedResultDto<TicketDto>>.Ok(result);
        }
    }
}
