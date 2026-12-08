using Metro.Shared.Entities;

namespace Metro.Domain.Validations.Entities
{
    public class ValidationRecord : Entity
    {
        public Guid TicketId { get; private set; }
        public Guid TripTemplateId { get; private set; }
        public DateOnly TripDate { get; private set; }
        public DateTime ValidatedAtUtc { get; private set; }
        public Guid LineIdSnapshot { get; private set; }
        public Guid TicketTypeIdSnapshot { get; private set; }

        private ValidationRecord()
        {
        }

        public ValidationRecord(
            Guid ticketId,
            Guid tripTemplateId,
            DateOnly tripDate,
            DateTime validatedAtUtc,
            Guid lineIdSnapshot,
            Guid ticketTypeIdSnapshot)
        {
            TicketId = ticketId;
            TripTemplateId = tripTemplateId;
            TripDate = tripDate;
            ValidatedAtUtc = validatedAtUtc;
            LineIdSnapshot = lineIdSnapshot;
            TicketTypeIdSnapshot = ticketTypeIdSnapshot;
        }
    }
}
