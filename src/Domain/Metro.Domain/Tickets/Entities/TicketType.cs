using Metro.Shared.Entities;

namespace Metro.Domain.Tickets.Entities
{
    public class TicketType : Entity
    {
        public string Name { get; private set; } = string.Empty;
        public decimal Price { get; private set; }
        public int ValidityDurationMinutes { get; private set; }
        public string ConditionsOfUse { get; private set; } = string.Empty;
        public int? PermittedJourneys { get; private set; }
        public bool IsOnSale { get; private set; } = true;

        private TicketType()
        {
        }

        public TicketType(
            string name,
            decimal price,
            int validityDurationMinutes,
            string conditionsOfUse,
            int? permittedJourneys,
            bool isOnSale = true)
        {
            Validate(name, price, validityDurationMinutes, permittedJourneys);

            Name = name.Trim();
            Price = price;
            ValidityDurationMinutes = validityDurationMinutes;
            ConditionsOfUse = conditionsOfUse?.Trim() ?? string.Empty;
            PermittedJourneys = permittedJourneys;
            IsOnSale = isOnSale;
        }

        public void Update(
            string name,
            decimal price,
            int validityDurationMinutes,
            string conditionsOfUse,
            int? permittedJourneys,
            bool? isOnSale = null)
        {
            Validate(name, price, validityDurationMinutes, permittedJourneys);

            Name = name.Trim();
            Price = price;
            ValidityDurationMinutes = validityDurationMinutes;
            ConditionsOfUse = conditionsOfUse?.Trim() ?? string.Empty;
            PermittedJourneys = permittedJourneys;
            if (isOnSale.HasValue)
            {
                IsOnSale = isOnSale.Value;
            }
        }

        public void Withdraw() => IsOnSale = false;

        private static void Validate(string name, decimal price, int validityDurationMinutes, int? permittedJourneys)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Ticket type name is required.", nameof(name));
            }

            if (price <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(price), "Price must be greater than zero.");
            }

            if (validityDurationMinutes <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(validityDurationMinutes), "Validity duration must be greater than zero.");
            }

            if (permittedJourneys.HasValue && permittedJourneys.Value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(permittedJourneys), "Permitted journeys must be greater than zero when specified.");
            }
        }
    }
}
