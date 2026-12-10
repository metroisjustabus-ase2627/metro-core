using System.Text.Json.Serialization;

namespace Metro.Domain.Occupancy
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum OccupancyLevel
    {
        Low = 1,
        Medium = 2,
        High = 3,
        Full = 4
    }
}
