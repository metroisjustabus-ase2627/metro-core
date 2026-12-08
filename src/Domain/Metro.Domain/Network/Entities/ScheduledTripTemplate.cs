using Metro.Shared.Entities;

namespace Metro.Domain.Network.Entities
{
    public class ScheduledTripTemplate : Entity
    {
        private readonly List<TripStopTime> _stopTimes = [];

        public Guid ScheduleId { get; private set; }
        public Guid LineId { get; private set; }
        public int? CapacityOverride { get; private set; }
        public IReadOnlyCollection<TripStopTime> StopTimes => _stopTimes.AsReadOnly();

        private ScheduledTripTemplate()
        {
        }

        public ScheduledTripTemplate(
            Guid scheduleId,
            Guid lineId,
            IEnumerable<(Guid StopId, TimeOnly ExpectedTime)> orderedStopTimes,
            int? capacityOverride = null)
        {
            if (capacityOverride.HasValue && capacityOverride.Value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacityOverride), "Capacity override must be greater than zero.");
            }

            var list = orderedStopTimes?.ToList() ?? [];
            if (list.Count < 2)
            {
                throw new ArgumentException("A scheduled trip must have at least two stop times.", nameof(orderedStopTimes));
            }

            for (var i = 1; i < list.Count; i++)
            {
                if (list[i].ExpectedTime <= list[i - 1].ExpectedTime)
                {
                    throw new ArgumentException("Stop times along a trip must strictly increase.", nameof(orderedStopTimes));
                }
            }

            ScheduleId = scheduleId;
            LineId = lineId;
            CapacityOverride = capacityOverride;

            for (var i = 0; i < list.Count; i++)
            {
                _stopTimes.Add(new TripStopTime(Id, list[i].StopId, i + 1, list[i].ExpectedTime));
            }
        }

        public int GetEffectiveCapacity(int lineDefaultCapacity)
            => CapacityOverride ?? lineDefaultCapacity;

        public void SetCapacityOverride(int? capacityOverride)
        {
            if (capacityOverride.HasValue && capacityOverride.Value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacityOverride), "Capacity override must be greater than zero.");
            }

            CapacityOverride = capacityOverride;
        }
    }
}
