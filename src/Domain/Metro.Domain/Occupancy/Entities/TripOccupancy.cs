namespace Metro.Domain.Occupancy.Entities
{
    public class TripOccupancy
    {
        public Guid TripTemplateId { get; private set; }
        public DateOnly TripDate { get; private set; }
        public int OccupancyCount { get; private set; }

        private TripOccupancy()
        {
        }

        public TripOccupancy(Guid tripTemplateId, DateOnly tripDate, int occupancyCount = 0)
        {
            TripTemplateId = tripTemplateId;
            TripDate = tripDate;
            OccupancyCount = occupancyCount;
        }
    }
}
