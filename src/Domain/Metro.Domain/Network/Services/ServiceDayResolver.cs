using Metro.Domain.Network.Enums;

namespace Metro.Domain.Network.Services
{
    public static class ServiceDayResolver
    {
        public static ServiceDayType Resolve(DateOnly date) => date.DayOfWeek switch
        {
            DayOfWeek.Saturday => ServiceDayType.Saturday,
            DayOfWeek.Sunday => ServiceDayType.Sunday,
            _ => ServiceDayType.Weekday
        };
    }
}
