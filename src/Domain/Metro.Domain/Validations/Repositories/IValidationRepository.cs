using Metro.Domain.Validations.Entities;

namespace Metro.Domain.Validations.Repositories
{
    public interface IValidationRepository
    {
        Task<ValidationRecord?> FindAcceptedAsync(Guid ticketId, Guid tripTemplateId, DateOnly tripDate, CancellationToken cancellationToken = default);
        Task AddValidationAsync(ValidationRecord record, CancellationToken cancellationToken = default);
        Task AddAttemptLogAsync(ValidationAttemptLog attemptLog, CancellationToken cancellationToken = default);
        Task<int> IncrementTripOccupancyAsync(Guid tripTemplateId, DateOnly tripDate, CancellationToken cancellationToken = default);
        Task<int> GetTripOccupancyCountAsync(Guid tripTemplateId, DateOnly tripDate, CancellationToken cancellationToken = default);
    }
}
