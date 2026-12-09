using Dapper;
using Metro.Application.Network.Repositories;
using Metro.Application.Network.ViewModels;
using Metro.Domain.Network.Enums;
using Metro.Domain.Network.Services;
using Metro.Infrastructure.PostgreSQL.Dapper.Sessions;

namespace Metro.Infrastructure.PostgreSQL.Dapper.Repositories
{
    public sealed class NetworkQueryRepository : INetworkQueryRepository
    {
        private readonly PostgreSQLSession _session;

        public NetworkQueryRepository(PostgreSQLSession session)
        {
            _session = session;
        }

        public async Task<IReadOnlyList<StopDto>> ListActiveStopsAsync(CancellationToken cancellationToken = default)
        {
            const string sql = """
                SELECT "Id", "Code", "Name", "IsActive"
                FROM "Stop"
                WHERE "IsActive" = TRUE
                ORDER BY "Code" ASC;
                """;

            var rows = await _session.Connection.QueryAsync<StopDto>(sql);
            return rows.ToList();
        }

        public async Task<IReadOnlyList<LineDto>> ListActiveLinesWithStopsAsync(CancellationToken cancellationToken = default)
        {
            const string linesSql = """
                SELECT "Id", "Code", "Name", "DefaultCapacity", "IsActive"
                FROM "Line"
                WHERE "IsActive" = TRUE
                ORDER BY "Code" ASC;
                """;

            const string stopsSql = """
                SELECT
                    ls."LineId",
                    ls."StopId",
                    s."Code",
                    s."Name",
                    ls."OrderIndex"
                FROM "LineStop" ls
                INNER JOIN "Stop" s ON s."Id" = ls."StopId"
                INNER JOIN "Line" l ON l."Id" = ls."LineId"
                WHERE l."IsActive" = TRUE
                ORDER BY ls."LineId", ls."OrderIndex" ASC;
                """;

            var lines = (await _session.Connection.QueryAsync<LineRow>(linesSql)).ToList();
            if (lines.Count == 0)
            {
                return [];
            }

            var lineStops = (await _session.Connection.QueryAsync<LineStopRow>(stopsSql))
                .GroupBy(x => x.LineId)
                .ToDictionary(
                    g => g.Key,
                    g => (IReadOnlyList<OrderedStopDto>)g
                        .OrderBy(s => s.OrderIndex)
                        .Select(s => new OrderedStopDto(s.StopId, s.Code, s.Name, s.OrderIndex))
                        .ToList());

            return lines
                .Select(l => new LineDto(
                    l.Id,
                    l.Code,
                    l.Name,
                    l.DefaultCapacity,
                    l.IsActive,
                    lineStops.TryGetValue(l.Id, out var stops) ? stops : []))
                .ToList();
        }

        public async Task<LineDto?> GetActiveLineAsync(Guid lineId, CancellationToken cancellationToken = default)
        {
            const string lineSql = """
                SELECT "Id", "Code", "Name", "DefaultCapacity", "IsActive"
                FROM "Line"
                WHERE "Id" = @LineId AND "IsActive" = TRUE
                LIMIT 1;
                """;

            var line = await _session.Connection.QuerySingleOrDefaultAsync<LineRow>(lineSql, new { LineId = lineId });
            if (line is null)
            {
                return null;
            }

            const string stopsSql = """
                SELECT ls."StopId", s."Code", s."Name", ls."OrderIndex"
                FROM "LineStop" ls
                INNER JOIN "Stop" s ON s."Id" = ls."StopId"
                WHERE ls."LineId" = @LineId
                ORDER BY ls."OrderIndex" ASC;
                """;

            var stops = (await _session.Connection.QueryAsync<OrderedStopDto>(stopsSql, new { LineId = lineId })).ToList();
            return new LineDto(line.Id, line.Code, line.Name, line.DefaultCapacity, line.IsActive, stops);
        }

        public async Task<StopDto?> GetActiveStopAsync(Guid stopId, CancellationToken cancellationToken = default)
        {
            const string sql = """
                SELECT "Id", "Code", "Name", "IsActive"
                FROM "Stop"
                WHERE "Id" = @StopId AND "IsActive" = TRUE
                LIMIT 1;
                """;

            return await _session.Connection.QuerySingleOrDefaultAsync<StopDto>(sql, new { StopId = stopId });
        }

        public async Task<IReadOnlyList<TripReadModel>> GetLineTripsForDateAsync(
            Guid lineId,
            ServiceDayType serviceDayType,
            DateOnly date,
            CancellationToken cancellationToken = default)
        {
            // HIS-D1: resolve schedule effective on @Date (or fallback to active schedule if date precedes initial EffectiveFrom).
            const string scheduleSql = """
                SELECT "Id"
                FROM "Schedule"
                WHERE "LineId" = @LineId
                  AND "ServiceDayType" = @ServiceDayType
                  AND "EffectiveFrom" <= @Date
                  AND ("EffectiveTo" IS NULL OR "EffectiveTo" >= @Date)
                ORDER BY "EffectiveFrom" DESC, "IsActive" DESC, "CreatedAt" DESC
                LIMIT 1;
                """;

            var scheduleId = await _session.Connection.QuerySingleOrDefaultAsync<Guid?>(
                scheduleSql,
                new { LineId = lineId, ServiceDayType = (int)serviceDayType, Date = date });

            if (!scheduleId.HasValue)
            {
                return [];
            }

            const string tripsSql = """
                SELECT
                    t."Id" AS "TripTemplateId",
                    t."LineId",
                    l."Code" AS "LineCode",
                    l."Name" AS "LineName",
                    COALESCE(t."CapacityOverride", l."DefaultCapacity") AS "EffectiveCapacity",
                    COALESCE(o."OccupancyCount", 0) AS "CurrentOccupancy"
                FROM "ScheduledTripTemplate" t
                INNER JOIN "Line" l ON l."Id" = t."LineId"
                LEFT JOIN "TripOccupancy" o ON o."TripTemplateId" = t."Id" AND o."TripDate" = @Date
                WHERE t."ScheduleId" = @ScheduleId
                  AND l."IsActive" = TRUE;
                """;

            var tripRows = (await _session.Connection.QueryAsync<TripHeaderRow>(
                tripsSql,
                new { ScheduleId = scheduleId.Value, Date = date })).ToList();

            if (tripRows.Count == 0)
            {
                return [];
            }

            return await HydrateStopTimesAsync(tripRows);
        }

        public async Task<IReadOnlyList<TripReadModel>> GetStopTripsForDateAsync(
            Guid stopId,
            ServiceDayType serviceDayType,
            DateOnly date,
            CancellationToken cancellationToken = default)
        {
            const string tripsSql = """
                WITH effective_schedules AS (
                    SELECT DISTINCT ON ("LineId") "Id", "LineId"
                    FROM "Schedule"
                    WHERE "ServiceDayType" = @ServiceDayType
                      AND "EffectiveFrom" <= @Date
                      AND ("EffectiveTo" IS NULL OR "EffectiveTo" >= @Date)
                    ORDER BY "LineId", "EffectiveFrom" DESC, "IsActive" DESC, "CreatedAt" DESC
                )
                SELECT DISTINCT
                    t."Id" AS "TripTemplateId",
                    t."LineId",
                    l."Code" AS "LineCode",
                    l."Name" AS "LineName",
                    COALESCE(t."CapacityOverride", l."DefaultCapacity") AS "EffectiveCapacity",
                    COALESCE(o."OccupancyCount", 0) AS "CurrentOccupancy"
                FROM "ScheduledTripTemplate" t
                INNER JOIN effective_schedules es ON es."Id" = t."ScheduleId"
                INNER JOIN "Line" l ON l."Id" = t."LineId"
                INNER JOIN "TripStopTime" tst ON tst."TripTemplateId" = t."Id"
                LEFT JOIN "TripOccupancy" o ON o."TripTemplateId" = t."Id" AND o."TripDate" = @Date
                WHERE tst."StopId" = @StopId
                  AND l."IsActive" = TRUE;
                """;

            var tripRows = (await _session.Connection.QueryAsync<TripHeaderRow>(
                tripsSql,
                new { StopId = stopId, ServiceDayType = (int)serviceDayType, Date = date })).ToList();

            if (tripRows.Count == 0)
            {
                return [];
            }

            return await HydrateStopTimesAsync(tripRows);
        }

        public async Task<TripReadModel?> GetTripReadModelAsync(
            Guid tripTemplateId,
            DateOnly date,
            CancellationToken cancellationToken = default)
        {
            var serviceDayType = ServiceDayResolver.Resolve(date);

            const string sql = """
                SELECT
                    t."Id" AS "TripTemplateId",
                    t."LineId",
                    l."Code" AS "LineCode",
                    l."Name" AS "LineName",
                    COALESCE(t."CapacityOverride", l."DefaultCapacity") AS "EffectiveCapacity",
                    COALESCE(o."OccupancyCount", 0) AS "CurrentOccupancy"
                FROM "ScheduledTripTemplate" t
                INNER JOIN "Schedule" s ON s."Id" = t."ScheduleId"
                INNER JOIN "Line" l ON l."Id" = t."LineId"
                LEFT JOIN "TripOccupancy" o ON o."TripTemplateId" = t."Id" AND o."TripDate" = @Date
                WHERE t."Id" = @TripTemplateId
                  AND l."IsActive" = TRUE
                  AND s."ServiceDayType" = @ServiceDayType
                  AND s."EffectiveFrom" <= @Date
                  AND (s."EffectiveTo" IS NULL OR s."EffectiveTo" >= @Date)
                LIMIT 1;
                """;

            var row = await _session.Connection.QuerySingleOrDefaultAsync<TripHeaderRow>(
                sql,
                new { TripTemplateId = tripTemplateId, ServiceDayType = (int)serviceDayType, Date = date });

            if (row is null)
            {
                return null;
            }

            var hydrated = await HydrateStopTimesAsync([row]);
            return hydrated.SingleOrDefault();
        }

        public async Task<TripValidationContextDto?> GetTripValidationContextAsync(
            Guid tripTemplateId,
            DateOnly date,
            CancellationToken cancellationToken = default)
        {
            var serviceDayType = ServiceDayResolver.Resolve(date);

            const string sql = """
                SELECT
                    t."Id" AS "TripTemplateId",
                    t."LineId",
                    COALESCE(t."CapacityOverride", l."DefaultCapacity") AS "EffectiveCapacity",
                    l."IsActive" AS "IsLineActive"
                FROM "ScheduledTripTemplate" t
                INNER JOIN "Schedule" s ON s."Id" = t."ScheduleId"
                INNER JOIN "Line" l ON l."Id" = t."LineId"
                WHERE t."Id" = @TripTemplateId
                  AND s."ServiceDayType" = @ServiceDayType
                  AND s."EffectiveFrom" <= @Date
                  AND (s."EffectiveTo" IS NULL OR s."EffectiveTo" >= @Date)
                LIMIT 1;
                """;

            var header = await _session.Connection.QuerySingleOrDefaultAsync<TripContextHeaderRow>(
                sql,
                new { TripTemplateId = tripTemplateId, ServiceDayType = (int)serviceDayType, Date = date });

            if (header is null)
            {
                return null;
            }

            const string stopTimesSql = """
                SELECT "StopId", "ExpectedTime"
                FROM "TripStopTime"
                WHERE "TripTemplateId" = @TripTemplateId
                ORDER BY "StopOrder" ASC;
                """;

            var stopTimes = (await _session.Connection.QueryAsync<StopTimeMinimalRow>(
                stopTimesSql,
                new { TripTemplateId = tripTemplateId }))
                .Select(x => (x.StopId, x.ExpectedTime))
                .ToList();

            return new TripValidationContextDto(
                header.TripTemplateId,
                header.LineId,
                header.EffectiveCapacity,
                header.IsLineActive,
                stopTimes);
        }

        private async Task<IReadOnlyList<TripReadModel>> HydrateStopTimesAsync(IReadOnlyList<TripHeaderRow> tripRows)
        {
            var tripIds = tripRows.Select(x => x.TripTemplateId).ToArray();
            const string stopsSql = """
                SELECT
                    tst."TripTemplateId",
                    tst."StopId",
                    s."Code" AS "StopCode",
                    s."Name" AS "StopName",
                    tst."StopOrder",
                    tst."ExpectedTime"
                FROM "TripStopTime" tst
                INNER JOIN "Stop" s ON s."Id" = tst."StopId"
                WHERE tst."TripTemplateId" = ANY(@TripIds)
                ORDER BY tst."TripTemplateId", tst."StopOrder" ASC;
                """;

            var stopTimesByTrip = (await _session.Connection.QueryAsync<TripStopRow>(stopsSql, new { TripIds = tripIds }))
                .GroupBy(x => x.TripTemplateId)
                .ToDictionary(
                    g => g.Key,
                    g => (IReadOnlyList<TripStopReadModel>)g
                        .OrderBy(s => s.StopOrder)
                        .Select(s => new TripStopReadModel(s.StopId, s.StopCode, s.StopName, s.StopOrder, s.ExpectedTime))
                        .ToList());

            return tripRows
                .Select(t => new TripReadModel(
                    t.TripTemplateId,
                    t.LineId,
                    t.LineCode,
                    t.LineName,
                    t.EffectiveCapacity,
                    t.CurrentOccupancy,
                    stopTimesByTrip.TryGetValue(t.TripTemplateId, out var stops) ? stops : []))
                .ToList();
        }

        private sealed class LineRow
        {
            public Guid Id { get; init; }
            public string Code { get; init; } = string.Empty;
            public string Name { get; init; } = string.Empty;
            public int DefaultCapacity { get; init; }
            public bool IsActive { get; init; }
        }

        private sealed class LineStopRow
        {
            public Guid LineId { get; init; }
            public Guid StopId { get; init; }
            public string Code { get; init; } = string.Empty;
            public string Name { get; init; } = string.Empty;
            public int OrderIndex { get; init; }
        }

        private sealed class TripHeaderRow
        {
            public Guid TripTemplateId { get; init; }
            public Guid LineId { get; init; }
            public string LineCode { get; init; } = string.Empty;
            public string LineName { get; init; } = string.Empty;
            public int EffectiveCapacity { get; init; }
            public int CurrentOccupancy { get; init; }
        }

        private sealed class TripStopRow
        {
            public Guid TripTemplateId { get; init; }
            public Guid StopId { get; init; }
            public string StopCode { get; init; } = string.Empty;
            public string StopName { get; init; } = string.Empty;
            public int StopOrder { get; init; }
            public TimeOnly ExpectedTime { get; init; }
        }

        private sealed class TripContextHeaderRow
        {
            public Guid TripTemplateId { get; init; }
            public Guid LineId { get; init; }
            public int EffectiveCapacity { get; init; }
            public bool IsLineActive { get; init; }
        }

        private sealed class StopTimeMinimalRow
        {
            public Guid StopId { get; init; }
            public TimeOnly ExpectedTime { get; init; }
        }
    }
}
