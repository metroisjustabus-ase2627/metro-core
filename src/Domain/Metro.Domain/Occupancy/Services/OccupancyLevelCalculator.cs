namespace Metro.Domain.Occupancy.Services
{
    public static class OccupancyLevelCalculator
    {
        public static OccupancyLevel Calculate(int occupancy, int capacity)
        {
            if (capacity <= 0)
            {
                return OccupancyLevel.Full;
            }

            if (occupancy <= 0)
            {
                return OccupancyLevel.Low;
            }

            var ratio = (double)occupancy / capacity;
            if (ratio >= 1.0)
            {
                return OccupancyLevel.Full;
            }

            if (ratio >= 0.80)
            {
                return OccupancyLevel.High;
            }

            if (ratio >= 0.50)
            {
                return OccupancyLevel.Medium;
            }

            return OccupancyLevel.Low;
        }

        public static int CalculateAvailableCapacity(int capacity, int occupancy)
            => Math.Max(0, capacity - Math.Max(0, occupancy));
    }
}
