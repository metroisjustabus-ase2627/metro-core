using Metro.Application.Disruptions.Repositories;
using Metro.Application.Messaging;
using Metro.Application.Network.Repositories;
using Metro.Application.Results;
using Metro.Application.Validations.Commands;
using Metro.Application.Validations.ViewModels;
using Metro.Domain.Tickets.Repositories;
using Metro.Domain.Validations;
using Metro.Domain.Validations.Entities;
using Metro.Domain.Validations.Repositories;
using Metro.Shared.Data;

namespace Metro.Application.Validations.Handlers
{
    public sealed class ValidateTicketHandler : IHandler<ValidateTicketCommand, ValidationResultDto>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly IValidationRepository _validationRepository;
        private readonly ITicketRepository _ticketRepository;
        private readonly INetworkQueryRepository _networkQueryRepository;
        private readonly IDisruptionQueryRepository _disruptionQueryRepository;

        public ValidateTicketHandler(
            IUnityOfWork unityOfWork,
            IValidationRepository validationRepository,
            ITicketRepository ticketRepository,
            INetworkQueryRepository networkQueryRepository,
            IDisruptionQueryRepository disruptionQueryRepository)
        {
            _unityOfWork = unityOfWork;
            _validationRepository = validationRepository;
            _ticketRepository = ticketRepository;
            _networkQueryRepository = networkQueryRepository;
            _disruptionQueryRepository = disruptionQueryRepository;
        }

        public async Task<ApiResult<ValidationResultDto>> Handle(ValidateTicketCommand request, CancellationToken cancellationToken)
        {
            // FR-VAL-04: idempotent repeat on same (TicketId, TripTemplateId, TripDate)
            var existingValidation = await _validationRepository.FindAcceptedAsync(
                request.TicketId,
                request.TripTemplateId,
                request.TripDate,
                cancellationToken);

            if (existingValidation is not null)
            {
                var existingTicket = await _ticketRepository.GetByIdAsync(request.TicketId, cancellationToken);
                var existingOccupancy = await _validationRepository.GetTripOccupancyCountAsync(
                    request.TripTemplateId,
                    request.TripDate,
                    cancellationToken);

                return ApiResult<ValidationResultDto>.Ok(
                    new ValidationResultDto(
                        Accepted: true,
                        Duplicate: true,
                        ReasonCode: null,
                        RemainingJourneys: existingTicket?.RemainingJourneys,
                        Occupancy: existingOccupancy,
                        TicketState: existingTicket?.ResolveState(request.TimestampUtc).ToString()),
                    "Ticket already validated for this trip.");
            }

            var ticket = await _ticketRepository.GetByIdAsync(request.TicketId, cancellationToken);
            if (ticket is null)
            {
                await RecordRejectedAttemptAsync(
                    request,
                    ValidationReasonCodes.UnknownTicket,
                    ticketTypeId: null,
                    lineId: null,
                    cancellationToken);

                return ApiResult<ValidationResultDto>.Ok(
                    new ValidationResultDto(false, false, ValidationReasonCodes.UnknownTicket, null, null, null),
                    "Validation rejected: unknown ticket.");
            }

            var tripContext = await _networkQueryRepository.GetTripValidationContextAsync(
                request.TripTemplateId,
                request.TripDate,
                cancellationToken);

            if (tripContext is null || !tripContext.IsLineActive)
            {
                await RecordRejectedAttemptAsync(
                    request,
                    ValidationReasonCodes.UnknownTrip,
                    ticket.TicketTypeId,
                    tripContext?.LineId,
                    cancellationToken);

                return ApiResult<ValidationResultDto>.Ok(
                    new ValidationResultDto(false, false, ValidationReasonCodes.UnknownTrip, ticket.RemainingJourneys, null, ticket.ResolveState(request.TimestampUtc).ToString()),
                    "Validation rejected: unknown trip.");
            }

            var isCancelled = await _disruptionQueryRepository.IsTripCancelledAsync(
                tripContext.LineId,
                request.TripTemplateId,
                request.TripDate,
                tripContext.StopTimes,
                cancellationToken);

            if (isCancelled)
            {
                await RecordRejectedAttemptAsync(
                    request,
                    ValidationReasonCodes.TripCancelled,
                    ticket.TicketTypeId,
                    tripContext.LineId,
                    cancellationToken);

                return ApiResult<ValidationResultDto>.Ok(
                    new ValidationResultDto(false, false, ValidationReasonCodes.TripCancelled, ticket.RemainingJourneys, null, ticket.ResolveState(request.TimestampUtc).ToString()),
                    "Validation rejected: trip cancelled.");
            }

            if (ticket.RemainingJourneys.HasValue && ticket.RemainingJourneys.Value <= 0)
            {
                await RecordRejectedAttemptAsync(
                    request,
                    ValidationReasonCodes.Exhausted,
                    ticket.TicketTypeId,
                    tripContext.LineId,
                    cancellationToken);

                return ApiResult<ValidationResultDto>.Ok(
                    new ValidationResultDto(false, false, ValidationReasonCodes.Exhausted, 0, null, ticket.ResolveState(request.TimestampUtc).ToString()),
                    "Validation rejected: ticket exhausted.");
            }

            if (ticket.ValidFromUtc.HasValue && request.TimestampUtc < ticket.ValidFromUtc.Value)
            {
                await RecordRejectedAttemptAsync(
                    request,
                    ValidationReasonCodes.NotYetValid,
                    ticket.TicketTypeId,
                    tripContext.LineId,
                    cancellationToken);

                return ApiResult<ValidationResultDto>.Ok(
                    new ValidationResultDto(false, false, ValidationReasonCodes.NotYetValid, ticket.RemainingJourneys, null, ticket.ResolveState(request.TimestampUtc).ToString()),
                    "Validation rejected: ticket not yet valid.");
            }

            if (ticket.ExpiresAtUtc.HasValue && request.TimestampUtc > ticket.ExpiresAtUtc.Value)
            {
                await RecordRejectedAttemptAsync(
                    request,
                    ValidationReasonCodes.Expired,
                    ticket.TicketTypeId,
                    tripContext.LineId,
                    cancellationToken);

                return ApiResult<ValidationResultDto>.Ok(
                    new ValidationResultDto(false, false, ValidationReasonCodes.Expired, ticket.RemainingJourneys, null, ticket.ResolveState(request.TimestampUtc).ToString()),
                    "Validation rejected: ticket expired.");
            }

            // All 4 FR-VAL-01 checks passed (VAL-D1: full bus still accepted).
            var record = new ValidationRecord(
                ticket.Id,
                request.TripTemplateId,
                request.TripDate,
                request.TimestampUtc,
                tripContext.LineId,
                ticket.TicketTypeId);

            var attemptLog = new ValidationAttemptLog(
                ticket.Id,
                request.TripTemplateId,
                request.TripDate,
                request.TimestampUtc,
                accepted: true,
                reasonCode: null,
                ticketTypeIdSnapshot: ticket.TicketTypeId,
                lineIdSnapshot: tripContext.LineId);

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _validationRepository.AddValidationAsync(record, cancellationToken);
                await _validationRepository.AddAttemptLogAsync(attemptLog, cancellationToken);

                ticket.ConsumeJourney(request.TimestampUtc);
                await _ticketRepository.UpdateAsync(ticket, cancellationToken);

                var newOccupancy = await _validationRepository.IncrementTripOccupancyAsync(
                    request.TripTemplateId,
                    request.TripDate,
                    cancellationToken);

                await _unityOfWork.CommitAsync(cancellationToken);

                return ApiResult<ValidationResultDto>.Ok(
                    new ValidationResultDto(
                        Accepted: true,
                        Duplicate: false,
                        ReasonCode: null,
                        RemainingJourneys: ticket.RemainingJourneys,
                        Occupancy: newOccupancy,
                        TicketState: ticket.ResolveState(request.TimestampUtc).ToString()),
                    "Validation accepted.");
            }
            catch (Exception ex) when (DatabaseExceptionInspector.IsUniqueViolation(ex))
            {
                await _unityOfWork.RollbackAsync(cancellationToken);

                var currentTicket = await _ticketRepository.GetByIdAsync(request.TicketId, cancellationToken);
                var currentOccupancy = await _validationRepository.GetTripOccupancyCountAsync(
                    request.TripTemplateId,
                    request.TripDate,
                    cancellationToken);

                return ApiResult<ValidationResultDto>.Ok(
                    new ValidationResultDto(
                        Accepted: true,
                        Duplicate: true,
                        ReasonCode: null,
                        RemainingJourneys: currentTicket?.RemainingJourneys,
                        Occupancy: currentOccupancy,
                        TicketState: currentTicket?.ResolveState(request.TimestampUtc).ToString()),
                    "Ticket already validated for this trip.");
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }

        private async Task RecordRejectedAttemptAsync(
            ValidateTicketCommand request,
            string reasonCode,
            Guid? ticketTypeId,
            Guid? lineId,
            CancellationToken cancellationToken)
        {
            var attempt = new ValidationAttemptLog(
                request.TicketId,
                request.TripTemplateId,
                request.TripDate,
                request.TimestampUtc,
                accepted: false,
                reasonCode: reasonCode,
                ticketTypeIdSnapshot: ticketTypeId,
                lineIdSnapshot: lineId);

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _validationRepository.AddAttemptLogAsync(attempt, cancellationToken);
                await _unityOfWork.CommitAsync(cancellationToken);
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }
    }
}
