using System.Data;
using Metro.Domain.Tickets.Entities;
using Metro.Domain.Tickets.Repositories;
using Metro.Domain.Validations.Entities;
using Metro.Domain.Validations.Repositories;
using Metro.Infrastructure.PostgreSQL.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Metro.Infrastructure.PostgreSQL.Repositories.Tickets
{
    public sealed class TicketTypeRepository : ITicketTypeRepository
    {
        private readonly PostgreSQLContext _context;

        public TicketTypeRepository(PostgreSQLContext context)
        {
            _context = context;
        }

        public async Task CreateAsync(TicketType ticketType, CancellationToken cancellationToken = default)
            => await _context.TicketTypes.AddAsync(ticketType, cancellationToken);

        public Task<TicketType?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => _context.TicketTypes.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        public Task UpdateAsync(TicketType ticketType, CancellationToken cancellationToken = default)
        {
            _context.TicketTypes.Update(ticketType);
            return Task.CompletedTask;
        }
    }

    public sealed class TicketRepository : ITicketRepository
    {
        private readonly PostgreSQLContext _context;

        public TicketRepository(PostgreSQLContext context)
        {
            _context = context;
        }

        public async Task CreateAsync(Ticket ticket, CancellationToken cancellationToken = default)
            => await _context.Tickets.AddAsync(ticket, cancellationToken);

        public Task<Ticket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => _context.Tickets.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        public Task UpdateAsync(Ticket ticket, CancellationToken cancellationToken = default)
        {
            _context.Tickets.Update(ticket);
            return Task.CompletedTask;
        }
    }

    public sealed class ValidationRepository : IValidationRepository
    {
        private readonly PostgreSQLContext _context;

        public ValidationRepository(PostgreSQLContext context)
        {
            _context = context;
        }

        public Task<ValidationRecord?> FindAcceptedAsync(
            Guid ticketId,
            Guid tripTemplateId,
            DateOnly tripDate,
            CancellationToken cancellationToken = default)
            => _context.ValidationRecords.FirstOrDefaultAsync(
                x => x.TicketId == ticketId
                    && x.TripTemplateId == tripTemplateId
                    && x.TripDate == tripDate,
                cancellationToken);

        public async Task AddValidationAsync(ValidationRecord record, CancellationToken cancellationToken = default)
            => await _context.ValidationRecords.AddAsync(record, cancellationToken);

        public async Task AddAttemptLogAsync(ValidationAttemptLog attemptLog, CancellationToken cancellationToken = default)
            => await _context.ValidationAttemptLogs.AddAsync(attemptLog, cancellationToken);

        public async Task<int> IncrementTripOccupancyAsync(
            Guid tripTemplateId,
            DateOnly tripDate,
            CancellationToken cancellationToken = default)
        {
            var connection = _context.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open)
            {
                await connection.OpenAsync(cancellationToken);
            }

            await using var command = connection.CreateCommand();
            command.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();
            command.CommandText = """
                INSERT INTO "TripOccupancy" ("TripTemplateId", "TripDate", "OccupancyCount")
                VALUES (@tripTemplateId, @tripDate, 1)
                ON CONFLICT ("TripTemplateId", "TripDate")
                DO UPDATE SET "OccupancyCount" = "TripOccupancy"."OccupancyCount" + 1
                RETURNING "OccupancyCount";
                """;

            var tripParam = command.CreateParameter();
            tripParam.ParameterName = "@tripTemplateId";
            tripParam.Value = tripTemplateId;
            command.Parameters.Add(tripParam);

            var dateParam = command.CreateParameter();
            dateParam.ParameterName = "@tripDate";
            dateParam.Value = tripDate;
            command.Parameters.Add(dateParam);

            var result = await command.ExecuteScalarAsync(cancellationToken);
            return Convert.ToInt32(result);
        }

        public async Task<int> GetTripOccupancyCountAsync(
            Guid tripTemplateId,
            DateOnly tripDate,
            CancellationToken cancellationToken = default)
        {
            var entry = await _context.TripOccupancies
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.TripTemplateId == tripTemplateId && x.TripDate == tripDate,
                    cancellationToken);

            return entry?.OccupancyCount ?? 0;
        }
    }
}
