using System.Text.Json.Serialization;

namespace Metro.Domain.Disruptions.Enums
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum DisruptionType
    {
        Delay = 1,
        Cancellation = 2,
        Diversion = 3,
        Other = 4
    }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum DisruptionScope
    {
        Line = 1,
        Stop = 2,
        Trip = 3,
        PeriodOnLine = 4
    }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum DisruptionStatus
    {
        Active = 1,
        Closed = 2
    }
}
