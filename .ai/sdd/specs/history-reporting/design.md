# Feature Design — `history-reporting` (`metro-core` & `Metro.Notifications`)

- **Feature folder:** `.ai/sdd/specs/history-reporting/`
- **Traces to:** `FR-HIS-01`, `FR-HIS-02`, `FR-HIS-03`, `NFR-DATA-01`, `NFR-SEC-02`

## 1. Architecture and Component Responsibilities

Follows CQRS read-path conventions (Dapper for all reporting queries) and EF Core schedule versioning on `Schedule` writes:

- **Domain (`Metro.Domain`):**
  - `Network/Entities/Schedule.cs`: adds `EffectiveFrom (DateOnly)` and `EffectiveTo (DateOnly?)` with invariant enforcing non-overlapping effective ranges per `(LineId, ServiceDayType)` (`FR-HIS-03`, `HIS-D1`).
- **Application (`Metro.Application`):**
  - `History/Queries/`:
    - `GetValidationReportQuery(DateOnly From, DateOnly To, Guid? LineId, Guid? TripTemplateId, Guid? TicketTypeId)` (`FR-HIS-01`).
    - `GetDisruptionHistoryQuery(DateOnly From, DateOnly To)` (`FR-HIS-02`).
    - `GetTicketIssuanceHistoryQuery(DateOnly From, DateOnly To)` (`FR-HIS-02`).
  - `History/Validators/`: verify `From <= To` and bounded range (`400 Bad Request` on inverted dates).
- **Infrastructure (`Metro.Infrastructure.PostgreSQL.Dapper`):**
  - `History/Repositories/HistoryQueryRepository.cs`: indexed SQL aggregations over `ValidationAttemptLog`, `ValidationRecord`, `Disruption`, and `Ticket`.
  - Updates `NetworkQueryRepository` date resolution predicate to `EffectiveFrom <= @Date AND (EffectiveTo IS NULL OR EffectiveTo >= @Date)` (`FR-HIS-03`).
- **Notifications History (`Metro.Notifications`):**
  - Exposes `[Authorize("Staff")] GET /api/v1/staff/history/notifications?from=...&to=...` querying sent notifications in the notification boundary (`HIS-D2`).
- **Presentation (`Metro.Api`):**
  - `HistoryController` (`/api/v1/staff/history/*`): `[Authorize("Staff")]` on every endpoint (`NFR-SEC-02`).

## 2. Schedule Versioning Flow (`FR-HIS-03`)

```mermaid
sequenceDiagram
    participant S as Staff (metro-web)
    participant API as SchedulesController
    participant H as UpsertScheduleHandler
    participant DB as PostgreSQL (Schedule Versions)

    S->>API: PUT /api/v1/lines/{L1}/schedules (effectiveFrom=2026-11-30)
    API->>H: Send(UpsertScheduleCommand)
    H->>DB: Close active Schedule V1 (EffectiveTo = 2026-11-29)
    H->>DB: Insert Schedule V2 (EffectiveFrom = 2026-11-30, EffectiveTo = null)
    Note over DB: Past consultation/history for 2026-11-29 still joins V1; 2026-11-30+ joins V2
```

## 3. Data Durability & Security (`NFR-DATA-01`, `NFR-SEC-02`)

- **Volume persistence:** `docker-compose.{yml,dev.yml,prod.yml}` mount `metro_*_pgdata:/var/lib/postgresql/data`, ensuring restarts/upgrades never drop historical tables.
- **No hard deletes on core operational tables:** Deactivation and closing flags preserve referential history.
