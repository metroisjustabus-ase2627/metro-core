namespace Metro.Application.Tickets.ViewModels
{
    public sealed record TicketTypeDto(
        Guid Id,
        string Name,
        decimal Price,
        int ValidityDurationMinutes,
        string ConditionsOfUse,
        int? PermittedJourneys,
        bool IsOnSale);

    public sealed record TicketDto(
        Guid Id,
        Guid TicketTypeId,
        string TypeName,
        decimal Price,
        string ConditionsOfUse,
        int ValidityDurationMinutes,
        int? PermittedJourneys,
        Guid OwnerUserId,
        string IdempotencyKey,
        int? RemainingJourneys,
        DateTime PurchasedAtUtc,
        DateTime? ActivatedAtUtc,
        DateTime? ValidFromUtc,
        DateTime? ExpiresAtUtc,
        string State);
}
