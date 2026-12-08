using Dapper;
using Metro.Application.Tickets.Repositories;
using Metro.Application.Tickets.ViewModels;
using Metro.Domain.Tickets.Enums;
using Metro.Infrastructure.PostgreSQL.Dapper.Sessions;

namespace Metro.Infrastructure.PostgreSQL.Dapper.Repositories
{
    public sealed class TicketQueryRepository : ITicketQueryRepository
    {
        private readonly PostgreSQLSession _session;

        public TicketQueryRepository(PostgreSQLSession session)
        {
            _session = session;
        }

        public async Task<IReadOnlyList<TicketTypeDto>> ListTicketTypesAsync(
            bool onSaleOnly,
            CancellationToken cancellationToken = default)
        {
            const string sql = """
                SELECT
                    "Id", "Name", "Price", "ValidityDurationMinutes",
                    "ConditionsOfUse", "PermittedJourneys", "IsOnSale"
                FROM "TicketType"
                WHERE (@OnSaleOnly = FALSE OR "IsOnSale" = TRUE)
                ORDER BY "Name" ASC;
                """;

            var rows = await _session.Connection.QueryAsync<TicketTypeDto>(sql, new { OnSaleOnly = onSaleOnly });
            return rows.ToList();
        }

        public async Task<TicketDto?> GetByIdempotencyKeyAsync(
            Guid ownerUserId,
            string idempotencyKey,
            CancellationToken cancellationToken = default)
        {
            const string sql = """
                SELECT
                    "Id", "TicketTypeId", "TypeNameSnapshot", "PriceSnapshot",
                    "ConditionsOfUseSnapshot", "ValidityDurationMinutesSnapshot",
                    "PermittedJourneysSnapshot", "OwnerUserId", "IdempotencyKey",
                    "RemainingJourneys", "PurchasedAtUtc", "ActivatedAtUtc",
                    "ValidFromUtc", "ExpiresAtUtc"
                FROM "Ticket"
                WHERE "OwnerUserId" = @OwnerUserId AND "IdempotencyKey" = @IdempotencyKey
                LIMIT 1;
                """;

            var row = await _session.Connection.QuerySingleOrDefaultAsync<TicketRow>(
                sql,
                new { OwnerUserId = ownerUserId, IdempotencyKey = idempotencyKey });

            return row is null ? null : MapToDto(row, DateTime.UtcNow);
        }

        public async Task<IReadOnlyList<TicketDto>> ListByOwnerAsync(
            Guid ownerUserId,
            CancellationToken cancellationToken = default)
        {
            const string sql = """
                SELECT
                    "Id", "TicketTypeId", "TypeNameSnapshot", "PriceSnapshot",
                    "ConditionsOfUseSnapshot", "ValidityDurationMinutesSnapshot",
                    "PermittedJourneysSnapshot", "OwnerUserId", "IdempotencyKey",
                    "RemainingJourneys", "PurchasedAtUtc", "ActivatedAtUtc",
                    "ValidFromUtc", "ExpiresAtUtc"
                FROM "Ticket"
                WHERE "OwnerUserId" = @OwnerUserId
                ORDER BY "PurchasedAtUtc" DESC;
                """;

            var now = DateTime.UtcNow;
            var rows = await _session.Connection.QueryAsync<TicketRow>(sql, new { OwnerUserId = ownerUserId });
            return rows.Select(r => MapToDto(r, now)).ToList();
        }

        public async Task<TicketDto?> GetByIdAsync(Guid ticketId, CancellationToken cancellationToken = default)
        {
            const string sql = """
                SELECT
                    "Id", "TicketTypeId", "TypeNameSnapshot", "PriceSnapshot",
                    "ConditionsOfUseSnapshot", "ValidityDurationMinutesSnapshot",
                    "PermittedJourneysSnapshot", "OwnerUserId", "IdempotencyKey",
                    "RemainingJourneys", "PurchasedAtUtc", "ActivatedAtUtc",
                    "ValidFromUtc", "ExpiresAtUtc"
                FROM "Ticket"
                WHERE "Id" = @TicketId
                LIMIT 1;
                """;

            var row = await _session.Connection.QuerySingleOrDefaultAsync<TicketRow>(sql, new { TicketId = ticketId });
            return row is null ? null : MapToDto(row, DateTime.UtcNow);
        }

        internal static TicketDto MapToDto(TicketRow row, DateTime utcNow)
        {
            var state = ResolveState(row.RemainingJourneys, row.ExpiresAtUtc, utcNow);
            return new TicketDto(
                row.Id,
                row.TicketTypeId,
                row.TypeNameSnapshot,
                row.PriceSnapshot,
                row.ConditionsOfUseSnapshot,
                row.ValidityDurationMinutesSnapshot,
                row.PermittedJourneysSnapshot,
                row.OwnerUserId,
                row.IdempotencyKey,
                row.RemainingJourneys,
                row.PurchasedAtUtc,
                row.ActivatedAtUtc,
                row.ValidFromUtc,
                row.ExpiresAtUtc,
                state.ToString());
        }

        private static TicketState ResolveState(int? remainingJourneys, DateTime? expiresAtUtc, DateTime utcNow)
        {
            if (remainingJourneys.HasValue && remainingJourneys.Value <= 0)
            {
                return TicketState.Exhausted;
            }

            if (expiresAtUtc.HasValue && utcNow > expiresAtUtc.Value)
            {
                return TicketState.Expired;
            }

            return TicketState.Active;
        }

        internal sealed class TicketRow
        {
            public Guid Id { get; init; }
            public Guid TicketTypeId { get; init; }
            public string TypeNameSnapshot { get; init; } = string.Empty;
            public decimal PriceSnapshot { get; init; }
            public string ConditionsOfUseSnapshot { get; init; } = string.Empty;
            public int ValidityDurationMinutesSnapshot { get; init; }
            public int? PermittedJourneysSnapshot { get; init; }
            public Guid OwnerUserId { get; init; }
            public string IdempotencyKey { get; init; } = string.Empty;
            public int? RemainingJourneys { get; init; }
            public DateTime PurchasedAtUtc { get; init; }
            public DateTime? ActivatedAtUtc { get; init; }
            public DateTime? ValidFromUtc { get; init; }
            public DateTime? ExpiresAtUtc { get; init; }
        }
    }
}
