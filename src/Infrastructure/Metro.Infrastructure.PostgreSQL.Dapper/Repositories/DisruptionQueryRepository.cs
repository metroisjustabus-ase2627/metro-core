using Dapper;
using Metro.Application.Disruptions.Repositories;
using Metro.Domain.Disruptions.Enums;
using Metro.Domain.Disruptions.Services;
using Metro.Infrastructure.PostgreSQL.Dapper.Sessions;

namespace Metro.Infrastructure.PostgreSQL.Dapper.Repositories
{
    public sealed class DisruptionQueryRepository : IDisruptionQueryRepository
    {
        private readonly PostgreSQLSession _session;

        public DisruptionQueryRepository(PostgreSQLSession session)
        {
            _session = session;
        }

        public async Task<IReadOnlyList<DisruptionViewModel>> ListActiveAsync(CancellationToken cancellationToken = default)
        {
            const string sql = """
                SELECT
                    "Id", "Type", "Scope", "TargetLineId", "TargetTripTemplateId", "TargetDate",
                    "StartsAtUtc", "EndsAtUtc", "DelayMinutes", "Description", "Status",
                    "CreatedAtUtc", "ClosedAtUtc"
                FROM "Disruption"
                WHERE "Status" = @ActiveStatus
                ORDER BY "StartsAtUtc" DESC;
                """;

            var rows = (await _session.Connection.QueryAsync<DisruptionRow>(
                sql,
                new { ActiveStatus = (int)DisruptionStatus.Active })).ToList();

            if (rows.Count == 0)
            {
                return [];
            }

            var stopsMap = await LoadAffectedStopsAsync(rows.Select(r => r.Id).ToArray());

            return rows.Select(r => new DisruptionViewModel(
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
                stopsMap.TryGetValue(r.Id, out var stopIds) ? stopIds : [])).ToList();
        }

        public async Task<IReadOnlyList<ActiveDisruptionSnapshot>> GetActiveSnapshotsAsync(CancellationToken cancellationToken = default)
        {
            const string sql = """
                SELECT
                    "Id", "Type", "Scope", "TargetLineId", "TargetTripTemplateId", "TargetDate",
                    "StartsAtUtc", "EndsAtUtc", "DelayMinutes", "Description"
                FROM "Disruption"
                WHERE "Status" = @ActiveStatus;
                """;

            var rows = (await _session.Connection.QueryAsync<DisruptionRow>(
                sql,
                new { ActiveStatus = (int)DisruptionStatus.Active })).ToList();

            if (rows.Count == 0)
            {
                return [];
            }

            var stopsMap = await LoadAffectedStopsAsync(rows.Select(r => r.Id).ToArray());

            return rows.Select(r => new ActiveDisruptionSnapshot(
                r.Id,
                (DisruptionType)r.Type,
                (DisruptionScope)r.Scope,
                r.TargetLineId,
                r.TargetTripTemplateId,
                r.TargetDate,
                r.StartsAtUtc,
                r.EndsAtUtc,
                r.DelayMinutes,
                r.Description,
                stopsMap.TryGetValue(r.Id, out var stopIds) ? stopIds : [])).ToList();
        }

        public async Task<bool> IsTripCancelledAsync(
            Guid lineId,
            Guid tripTemplateId,
            DateOnly tripDate,
            IReadOnlyList<(Guid StopId, TimeOnly ExpectedTime)> stopTimes,
            CancellationToken cancellationToken = default)
        {
            var activeSnapshots = await GetActiveSnapshotsAsync(cancellationToken);
            var overlay = DisruptionOverlayService.ComputeOverlay(lineId, tripTemplateId, tripDate, stopTimes, activeSnapshots);
            return overlay.IsCancelled;
        }

        private async Task<Dictionary<Guid, IReadOnlyList<Guid>>> LoadAffectedStopsAsync(Guid[] disruptionIds)
        {
            const string stopsSql = """
                SELECT "DisruptionId", "StopId"
                FROM "DisruptionAffectedStop"
                WHERE "DisruptionId" = ANY(@DisruptionIds);
                """;

            var stopRows = await _session.Connection.QueryAsync<AffectedStopRow>(stopsSql, new { DisruptionIds = disruptionIds });
            return stopRows
                .GroupBy(x => x.DisruptionId)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<Guid>)g.Select(x => x.StopId).ToList());
        }

        internal sealed class DisruptionRow
        {
            public Guid Id { get; init; }
            public int Type { get; init; }
            public int Scope { get; init; }
            public Guid? TargetLineId { get; init; }
            public Guid? TargetTripTemplateId { get; init; }
            public DateOnly? TargetDate { get; init; }
            public DateTime StartsAtUtc { get; init; }
            public DateTime EndsAtUtc { get; init; }
            public int? DelayMinutes { get; init; }
            public string Description { get; init; } = string.Empty;
            public int Status { get; init; }
            public DateTime CreatedAtUtc { get; init; }
            public DateTime? ClosedAtUtc { get; init; }
        }

        internal sealed class AffectedStopRow
        {
            public Guid DisruptionId { get; init; }
            public Guid StopId { get; init; }
        }
    }
}
