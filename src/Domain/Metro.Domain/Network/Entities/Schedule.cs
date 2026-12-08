using Metro.Domain.Network.Enums;
using Metro.Shared.Entities;

namespace Metro.Domain.Network.Entities
{
    public class Schedule : Entity
    {
        private readonly List<ScheduledTripTemplate> _trips = [];

        public Guid LineId { get; private set; }
        public ServiceDayType ServiceDayType { get; private set; }
        public DateOnly EffectiveFrom { get; private set; }
        public DateOnly? EffectiveTo { get; private set; }
        public bool IsActive { get; private set; } = true;
        public IReadOnlyCollection<ScheduledTripTemplate> Trips => _trips.AsReadOnly();

        private Schedule()
        {
        }

        public Schedule(Guid lineId, ServiceDayType serviceDayType, DateOnly effectiveFrom, DateOnly? effectiveTo = null)
        {
            if (effectiveTo.HasValue && effectiveTo.Value < effectiveFrom)
            {
                throw new ArgumentException("EffectiveTo cannot precede EffectiveFrom.", nameof(effectiveTo));
            }

            LineId = lineId;
            ServiceDayType = serviceDayType;
            EffectiveFrom = effectiveFrom;
            EffectiveTo = effectiveTo;
            IsActive = true;
        }

        public void AddTrip(ScheduledTripTemplate trip)
        {
            _trips.Add(trip);
        }

        public void CloseEffectiveRange(DateOnly effectiveTo)
        {
            if (effectiveTo < EffectiveFrom)
            {
                EffectiveTo = EffectiveFrom;
                IsActive = false;
                return;
            }

            EffectiveTo = effectiveTo;
            IsActive = false;
        }
    }
}
