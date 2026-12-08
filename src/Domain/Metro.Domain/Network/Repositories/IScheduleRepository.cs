using Metro.Domain.Network.Entities;
using Metro.Domain.Network.Enums;

namespace Metro.Domain.Network.Repositories
{
    public interface IScheduleRepository
    {
        Task CreateAsync(Schedule schedule, CancellationToken cancellationToken = default);
        Task<Schedule?> GetCurrentActiveAsync(Guid lineId, ServiceDayType serviceDayType, CancellationToken cancellationToken = default);
        Task<ScheduledTripTemplate?> GetTripTemplateByIdAsync(Guid tripTemplateId, CancellationToken cancellationToken = default);
        Task UpdateAsync(Schedule schedule, CancellationToken cancellationToken = default);
        Task UpdateTripTemplateAsync(ScheduledTripTemplate tripTemplate, CancellationToken cancellationToken = default);
    }
}
