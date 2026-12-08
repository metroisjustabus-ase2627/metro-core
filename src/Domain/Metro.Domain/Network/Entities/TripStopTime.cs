using Metro.Shared.Entities;

namespace Metro.Domain.Network.Entities
{
    public class TripStopTime : Entity
    {
        public Guid TripTemplateId { get; private set; }
        public Guid StopId { get; private set; }
        public int StopOrder { get; private set; }
        public TimeOnly ExpectedTime { get; private set; }

        private TripStopTime()
        {
        }

        public TripStopTime(Guid tripTemplateId, Guid stopId, int stopOrder, TimeOnly expectedTime)
        {
            if (stopOrder < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(stopOrder), "Stop order must be >= 1.");
            }

            TripTemplateId = tripTemplateId;
            StopId = stopId;
            StopOrder = stopOrder;
            ExpectedTime = expectedTime;
        }
    }
}
