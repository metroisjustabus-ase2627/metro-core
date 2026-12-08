namespace Metro.Application.Validations.ViewModels
{
    public sealed record ValidationResultDto(
        bool Accepted,
        bool Duplicate,
        string? ReasonCode,
        int? RemainingJourneys,
        int? Occupancy,
        string? TicketState);
}
