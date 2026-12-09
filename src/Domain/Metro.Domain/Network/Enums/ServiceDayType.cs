using System.Text.Json.Serialization;

namespace Metro.Domain.Network.Enums
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum ServiceDayType
    {
        Weekday = 1,
        Saturday = 2,
        Sunday = 3
    }
}
