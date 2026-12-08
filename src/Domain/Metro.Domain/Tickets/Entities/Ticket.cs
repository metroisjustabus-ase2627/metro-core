using Metro.Domain.Tickets.Enums;
using Metro.Shared.Entities;

namespace Metro.Domain.Tickets.Entities
{
    public class Ticket : Entity
    {
        public Guid TicketTypeId { get; private set; }
        public string TypeNameSnapshot { get; private set; } = string.Empty;
        public decimal PriceSnapshot { get; private set; }
        public string ConditionsOfUseSnapshot { get; private set; } = string.Empty;
        public int ValidityDurationMinutesSnapshot { get; private set; }
        public int? PermittedJourneysSnapshot { get; private set; }
        public Guid OwnerUserId { get; private set; }
        public string IdempotencyKey { get; private set; } = string.Empty;
        public int? RemainingJourneys { get; private set; }
        public DateTime PurchasedAtUtc { get; private set; }
        public DateTime? ActivatedAtUtc { get; private set; }
        public DateTime? ValidFromUtc { get; private set; }
        public DateTime? ExpiresAtUtc { get; private set; }
        public TicketState PersistedState { get; private set; } = TicketState.Active;

        private Ticket()
        {
        }

        public Ticket(
            TicketType ticketType,
            Guid ownerUserId,
            string idempotencyKey,
            DateTime purchasedAtUtc)
        {
            ArgumentNullException.ThrowIfNull(ticketType);

            if (ownerUserId == Guid.Empty)
            {
                throw new ArgumentException("OwnerUserId is required.", nameof(ownerUserId));
            }

            if (string.IsNullOrWhiteSpace(idempotencyKey))
            {
                throw new ArgumentException("IdempotencyKey is required.", nameof(idempotencyKey));
            }

            TicketTypeId = ticketType.Id;
            TypeNameSnapshot = ticketType.Name;
            PriceSnapshot = ticketType.Price;
            ConditionsOfUseSnapshot = ticketType.ConditionsOfUse;
            ValidityDurationMinutesSnapshot = ticketType.ValidityDurationMinutes;
            PermittedJourneysSnapshot = ticketType.PermittedJourneys;
            OwnerUserId = ownerUserId;
            IdempotencyKey = idempotencyKey.Trim();
            RemainingJourneys = ticketType.PermittedJourneys;
            PurchasedAtUtc = purchasedAtUtc;
            PersistedState = TicketState.Active;

            // Q-01 (accepted 2026-12-03): journey-based tickets start validity at acquisition;
            // time-based passes (unlimited journeys) activate at first validation.
            if (ticketType.PermittedJourneys.HasValue)
            {
                ActivatedAtUtc = purchasedAtUtc;
                ValidFromUtc = purchasedAtUtc;
                ExpiresAtUtc = purchasedAtUtc.AddMinutes(ticketType.ValidityDurationMinutes);
            }
        }

        public TicketState ResolveState(DateTime utcNow)
        {
            if (RemainingJourneys.HasValue && RemainingJourneys.Value <= 0)
            {
                return TicketState.Exhausted;
            }

            if (ExpiresAtUtc.HasValue && utcNow > ExpiresAtUtc.Value)
            {
                return TicketState.Expired;
            }

            return TicketState.Active;
        }

        public void ConsumeJourney(DateTime validationTimeUtc)
        {
            if (PermittedJourneysSnapshot is null && ActivatedAtUtc is null)
            {
                ActivatedAtUtc = validationTimeUtc;
                ValidFromUtc = validationTimeUtc;
                ExpiresAtUtc = validationTimeUtc.AddMinutes(ValidityDurationMinutesSnapshot);
            }

            if (RemainingJourneys.HasValue)
            {
                if (RemainingJourneys.Value <= 0)
                {
                    throw new InvalidOperationException("Ticket has no remaining journeys.");
                }

                RemainingJourneys -= 1;
                if (RemainingJourneys.Value == 0)
                {
                    PersistedState = TicketState.Exhausted;
                }
            }
        }
    }
}
