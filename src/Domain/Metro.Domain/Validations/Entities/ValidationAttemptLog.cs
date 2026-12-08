using Metro.Shared.Entities;

namespace Metro.Domain.Validations.Entities
{
    public class ValidationAttemptLog : Entity
    {
        public Guid SubmittedTicketId { get; private set; }
        public Guid SubmittedTripTemplateId { get; private set; }
        public DateOnly TripDate { get; private set; }
        public DateTime AttemptedAtUtc { get; private set; }
        public bool Accepted { get; private set; }
        public string? ReasonCode { get; private set; }
        public Guid? TicketTypeIdSnapshot { get; private set; }
        public Guid? LineIdSnapshot { get; private set; }

        private ValidationAttemptLog()
        {
        }

        public ValidationAttemptLog(
            Guid submittedTicketId,
            Guid submittedTripTemplateId,
            DateOnly tripDate,
            DateTime attemptedAtUtc,
            bool accepted,
            string? reasonCode,
            Guid? ticketTypeIdSnapshot,
            Guid? lineIdSnapshot)
        {
            SubmittedTicketId = submittedTicketId;
            SubmittedTripTemplateId = submittedTripTemplateId;
            TripDate = tripDate;
            AttemptedAtUtc = attemptedAtUtc;
            Accepted = accepted;
            ReasonCode = reasonCode;
            TicketTypeIdSnapshot = ticketTypeIdSnapshot;
            LineIdSnapshot = lineIdSnapshot;
        }
    }
}
