using System.Text.Json.Serialization;

namespace Metro.Domain.Tickets.Enums
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum TicketState
    {
        Active = 1,
        Exhausted = 2,
        Expired = 3
    }
}
