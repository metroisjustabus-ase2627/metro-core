using Dapper;
using Metro.Application.Disruptions.Repositories;
using Metro.Application.History;
using Metro.Application.Tickets.ViewModels;
using Metro.Domain.Disruptions.Enums;
using Metro.Infrastructure.PostgreSQL.Dapper.Sessions;

namespace Metro.Infrastructure.PostgreSQL.Dapper.Repositories
{
    public sealed class HistoryQueryRepository : IHistoryQueryRepository
    {
        private readonly PostgreSQLSession _session;

        public HistoryQueryRepository(PostgreSQLSession session)
        {
            _session = session;
        }

        public async Task<ValidationReportDto> GetValidationReportAsync(
            DateOnly from,
            DateOnly to,
            Guid? lineId,
            Guid? tripTemplateId,
            Guid? ticketTypeId,
            CancellationToken cancellationToken = default)
        {
            var fromUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            var toExclusiveUtc = to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

            const string sql = """
                SELECT
                    "Accepted",
                    COALESCE("ReasonCode", '') AS "ReasonCode",
                    COUNT(*)::int AS "Count"
                FROM "ValidationAttemptLog"
                WHERE "AttemptedAtUtc" >= @FromUtc
                  AND "AttemptedAtUtc" < @ToExclusiveUtc
                  AND (@LineId IS NULL OR "LineIdSnapshot" = @LineId)
                  AND (@TripTemplateId IS NULL OR "SubmittedTripTemplateId" = @TripTemplateId)
                  AND (@TicketTypeId IS NULL OR "TicketTypeIdSnapshot" = @TicketTypeId)
                GROUP BY "Accepted", "ReasonCode";
                """;

            var rows = (await _session.Connection.QueryAsync<ValidationAggregateRow>(
                sql,
                new
                {
                    FromUtc = fromUtc,
                    ToExclusiveUtc = toExclusiveUtc,
                    LineId = lineId,
                    TripTemplateId = tripTemplateId,
                    TicketTypeId = ticketTypeId
                })).ToList();

            var accepted = rows.Where(r => r.Accepted).Sum(r => r.Count);
            var rejectedByReason = rows
                .Where(r => !r.Accepted && !string.IsNullOrEmpty(r.ReasonCode))
                .ToDictionary(r => r.ReasonCode, r => r.Count);
            var rejected = rows.Where(r => !r.Accepted).Sum(r => r.Count);

            return new ValidationReportDto(from, to, accepted, rejected, accepted + rejected, rejectedByReason);
        }

        public async Task<PagedResultDto<DisruptionViewModel>> GetDisruptionHistoryAsync(
            DateOnly from,
            DateOnly to,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            var fromUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            var toExclusiveUtc = to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

            const string countSql = """
                SELECT COUNT(*)::int
                FROM "Disruption"
                WHERE "StartsAtUtc" < @ToExclusiveUtc AND "EndsAtUtc" >= @FromUtc;
                """;

            var totalCount = await _session.Connection.ExecuteScalarAsync<int>(
                countSql,
                new { FromUtc = fromUtc, ToExclusiveUtc = toExclusiveUtc });

            if (totalCount == 0)
            {
                return new PagedResultDto<DisruptionViewModel>([], page, pageSize, 0);
            }

            const string itemsSql = """
                SELECT
                    "Id", "Type", "Scope", "TargetLineId", "TargetTripTemplateId", "TargetDate",
                    "StartsAtUtc", "EndsAtUtc", "DelayMinutes", "Description", "Status",
                    "CreatedAtUtc", "ClosedAtUtc"
                FROM "Disruption"
                WHERE "StartsAtUtc" < @ToExclusiveUtc AND "EndsAtUtc" >= @FromUtc
                ORDER BY "StartsAtUtc" DESC
                LIMIT @PageSize OFFSET @Offset;
                """;

            var rows = (await _session.Connection.QueryAsync<DisruptionQueryRepository.DisruptionRow>(
                itemsSql,
                new
                {
                    FromUtc = fromUtc,
                    ToExclusiveUtc = toExclusiveUtc,
                    PageSize = pageSize,
                    Offset = (page - 1) * pageSize
                })).ToList();

            var ids = rows.Select(r => r.Id).ToArray();
            const string stopsSql = """
                SELECT "DisruptionId", "StopId"
                FROM "DisruptionAffectedStop"
                WHERE "DisruptionId" = ANY(@Ids);
                """;
            var stopsMap = (await _session.Connection.QueryAsync<DisruptionQueryRepository.AffectedStopRow>(stopsSql, new { Ids = ids }))
                .GroupBy(x => x.DisruptionId)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<Guid>)g.Select(x => x.StopId).ToList());

            var items = rows.Select(r => new DisruptionViewModel(
                r.Id,
                ((DisruptionType)r.Type).ToString(),
                ((DisruptionScope)r.Scope).ToString(),
                r.TargetLineId,
                r.TargetTripTemplateId,
                r.TargetDate,
                r.StartsAtUtc,
                r.EndsAtUtc,
                r.DelayMinutes,
                r.Description,
                ((DisruptionStatus)r.Status).ToString(),
                r.CreatedAtUtc,
                r.ClosedAtUtc,
                stopsMap.TryGetValue(r.Id, out var s) ? s : [])).ToList();

            return new PagedResultDto<DisruptionViewModel>(items, page, pageSize, totalCount);
        }

        public async Task<PagedResultDto<TicketDto>> GetTicketIssuanceHistoryAsync(
            DateOnly from,
            DateOnly to,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            var fromUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            var toExclusiveUtc = to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

            const string countSql = """
                SELECT COUNT(*)::int
                FROM "Ticket"
                WHERE "PurchasedAtUtc" >= @FromUtc AND "PurchasedAtUtc" < @ToExclusiveUtc;
                """;

            var totalCount = await _session.Connection.ExecuteScalarAsync<int>(
                countSql,
                new { FromUtc = fromUtc, ToExclusiveUtc = toExclusiveUtc });

            if (totalCount == 0)
            {
                return new PagedResultDto<TicketDto>([], page, pageSize, 0);
            }

            const string itemsSql = """
                SELECT
                    "Id", "TicketTypeId", "TypeNameSnapshot", "PriceSnapshot",
                    "ConditionsOfUseSnapshot", "ValidityDurationMinutesSnapshot",
                    "PermittedJourneysSnapshot", "OwnerUserId", "IdempotencyKey",
                    "RemainingJourneys", "PurchasedAtUtc", "ActivatedAtUtc",
                    "ValidFromUtc", "ExpiresAtUtc"
                FROM "Ticket"
                WHERE "PurchasedAtUtc" >= @FromUtc AND "PurchasedAtUtc" < @ToExclusiveUtc
                ORDER BY "PurchasedAtUtc" DESC
                LIMIT @PageSize OFFSET @Offset;
                """;

            var now = DateTime.UtcNow;
            var rows = await _session.Connection.QueryAsync<TicketQueryRepository.TicketRow>(
                itemsSql,
                new
                {
                    FromUtc = fromUtc,
                    ToExclusiveUtc = toExclusiveUtc,
                    PageSize = pageSize,
                    Offset = (page - 1) * pageSize
                });

            var items = rows.Select(r => TicketQueryRepository.MapToDto(r, now)).ToList();
            return new PagedResultDto<TicketDto>(items, page, pageSize, totalCount);
        }

        private sealed class ValidationAggregateRow
        {
            public bool Accepted { get; init; }
            public string ReasonCode { get; init; } = string.Empty;
            public int Count { get; init; }
        }
    }
}
