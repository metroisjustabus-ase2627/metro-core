using Metro.Domain.Disruptions.Entities;
using Metro.Domain.Disruptions.Repositories;
using Metro.Domain.Messaging;
using Metro.Infrastructure.PostgreSQL.Contexts;
using Microsoft.EntityFrameworkCore;

namespace Metro.Infrastructure.PostgreSQL.Repositories.Disruptions
{
    public sealed class DisruptionRepository : IDisruptionRepository
    {
        private readonly PostgreSQLContext _context;

        public DisruptionRepository(PostgreSQLContext context)
        {
            _context = context;
        }

        public async Task CreateAsync(Disruption disruption, CancellationToken cancellationToken = default)
            => await _context.Disruptions.AddAsync(disruption, cancellationToken);

        public Task<Disruption?> GetByIdWithStopsAsync(Guid id, CancellationToken cancellationToken = default)
            => _context.Disruptions
                .Include(x => x.AffectedStops)
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        public Task UpdateAsync(Disruption disruption, CancellationToken cancellationToken = default)
        {
            if (_context.Entry(disruption).State == EntityState.Detached)
            {
                _context.Disruptions.Update(disruption);
            }

            return Task.CompletedTask;
        }
    }

    public sealed class OutboxRepository : IOutboxRepository
    {
        private readonly PostgreSQLContext _context;

        public OutboxRepository(PostgreSQLContext context)
        {
            _context = context;
        }

        public async Task AddAsync(OutboxMessage message, CancellationToken cancellationToken = default)
            => await _context.OutboxMessages.AddAsync(message, cancellationToken);

        public async Task<IReadOnlyList<OutboxMessage>> GetUnpublishedBatchAsync(int batchSize, CancellationToken cancellationToken = default)
            => await _context.OutboxMessages
                .Where(x => x.PublishedAtUtc == null)
                .OrderBy(x => x.OccurredAtUtc)
                .Take(batchSize)
                .ToListAsync(cancellationToken);

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
            => _context.SaveChangesAsync(cancellationToken);
    }
}
