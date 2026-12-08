using Metro.Domain.Network.Entities;
using Metro.Domain.Network.Enums;
using Metro.Domain.Network.Repositories;
using Metro.Infrastructure.PostgreSQL.Contexts;
using Microsoft.EntityFrameworkCore;

namespace Metro.Infrastructure.PostgreSQL.Repositories.Network
{
    public sealed class StopRepository : IStopRepository
    {
        private readonly PostgreSQLContext _context;

        public StopRepository(PostgreSQLContext context)
        {
            _context = context;
        }

        public async Task CreateAsync(Stop stop, CancellationToken cancellationToken = default)
            => await _context.Stops.AddAsync(stop, cancellationToken);

        public Task<Stop?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => _context.Stops.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        public Task<Stop?> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
            => _context.Stops.FirstOrDefaultAsync(x => x.Code == code, cancellationToken);

        public async Task<IReadOnlyList<Stop>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
        {
            var idList = ids.Distinct().ToList();
            return await _context.Stops
                .Where(x => idList.Contains(x.Id))
                .ToListAsync(cancellationToken);
        }

        public Task UpdateAsync(Stop stop, CancellationToken cancellationToken = default)
        {
            _context.Stops.Update(stop);
            return Task.CompletedTask;
        }
    }

    public sealed class LineRepository : ILineRepository
    {
        private readonly PostgreSQLContext _context;

        public LineRepository(PostgreSQLContext context)
        {
            _context = context;
        }

        public async Task CreateAsync(Line line, CancellationToken cancellationToken = default)
            => await _context.Lines.AddAsync(line, cancellationToken);

        public Task<Line?> GetByIdWithStopsAsync(Guid id, CancellationToken cancellationToken = default)
            => _context.Lines
                .Include(x => x.Stops)
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        public Task<Line?> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
            => _context.Lines.FirstOrDefaultAsync(x => x.Code == code, cancellationToken);

        public async Task<IReadOnlyList<Line>> GetActiveLinesContainingStopAsync(Guid stopId, CancellationToken cancellationToken = default)
            => await _context.Lines
                .Include(x => x.Stops)
                .Where(x => x.IsActive && x.Stops.Any(s => s.StopId == stopId))
                .ToListAsync(cancellationToken);

        public Task UpdateAsync(Line line, CancellationToken cancellationToken = default)
        {
            if (_context.Entry(line).State == EntityState.Detached)
            {
                _context.Lines.Update(line);
            }

            return Task.CompletedTask;
        }
    }

    public sealed class ScheduleRepository : IScheduleRepository
    {
        private readonly PostgreSQLContext _context;

        public ScheduleRepository(PostgreSQLContext context)
        {
            _context = context;
        }

        public async Task CreateAsync(Schedule schedule, CancellationToken cancellationToken = default)
            => await _context.Schedules.AddAsync(schedule, cancellationToken);

        public Task<Schedule?> GetCurrentActiveAsync(Guid lineId, ServiceDayType serviceDayType, CancellationToken cancellationToken = default)
            => _context.Schedules
                .Where(x => x.LineId == lineId && x.ServiceDayType == serviceDayType && x.EffectiveTo == null)
                .OrderByDescending(x => x.EffectiveFrom)
                .FirstOrDefaultAsync(cancellationToken);

        public Task<ScheduledTripTemplate?> GetTripTemplateByIdAsync(Guid tripTemplateId, CancellationToken cancellationToken = default)
            => _context.ScheduledTripTemplates
                .Include(x => x.StopTimes)
                .FirstOrDefaultAsync(x => x.Id == tripTemplateId, cancellationToken);

        public Task UpdateAsync(Schedule schedule, CancellationToken cancellationToken = default)
        {
            _context.Schedules.Update(schedule);
            return Task.CompletedTask;
        }

        public Task UpdateTripTemplateAsync(ScheduledTripTemplate tripTemplate, CancellationToken cancellationToken = default)
        {
            _context.ScheduledTripTemplates.Update(tripTemplate);
            return Task.CompletedTask;
        }
    }
}
