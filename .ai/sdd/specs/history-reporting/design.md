# Feature Design — `history-reporting` (`metro-core` + `Metro.Notifications`)

- **Feature folder:** `.ai/sdd/specs/history-reporting/`
- **Traces to:** `FR-HIS-01`, `FR-HIS-02`, `FR-HIS-03`, `NFR-DATA-01`, `NFR-SEC-02`

## 1. Architecture, Domain Entities, and Component Responsibilities

Follows CQRS read-path conventions (Dapper for all reporting aggregations) and EF Core schedule versioning on `Schedule` writes:

- **Domain (`Metro.Domain`):**
  - `Network/Entities/Schedule.cs`: adds `EffectiveFrom (DateOnly)` and `EffectiveTo (DateOnly?)` with invariant enforcing non-overlapping effective ranges per `(LineId, ServiceDayType)` (`FR-HIS-03`, `HIS-D1`).
- **Application (`Metro.Application`):**
  - `History/Queries/`:
    - `GetValidationReportQuery(DateOnly From, DateOnly To, Guid? LineId, Guid? TripTemplateId, Guid? TicketTypeId)` (`FR-HIS-01`).
    - `GetDisruptionHistoryQuery(DateOnly From, DateOnly To, int Page, int PageSize)` (`FR-HIS-02`).
    - `GetTicketIssuanceHistoryQuery(DateOnly From, DateOnly To, int Page, int PageSize)` (`FR-HIS-02`).
  - `History/Validators/`: verify `From <= To`, span `<= 366` days (`HIS-D3`), and `Page >= 1`, `1 <= PageSize <= 100` (`400 Bad Request` on invalid input).
- **Infrastructure (`Metro.Infrastructure.PostgreSQL` & `Dapper`):**
  - EF Core migration adding `EffectiveFrom` / `EffectiveTo` columns and non-overlapping index on `Schedule`.
  - `History/Repositories/HistoryQueryRepository.cs`: indexed Dapper SQL aggregations over `ValidationAttemptLog`, `ValidationRecord`, `Disruption`, and `Ticket`.
  - Updates `NetworkQueryRepository` date resolution predicate to `EffectiveFrom <= @Date AND (EffectiveTo IS NULL OR EffectiveTo >= @Date)` (`FR-HIS-03`, aligned with `network-consultation` `NC-Q2`).
- **Notifications History (`Metro.Notifications`, blocked on `Q-02`):**
  - Exposes `[Authorize("Staff")] GET /api/v1/staff/history/notifications?from=...&to=...&page=...&pageSize=...` querying sent notifications in the notification boundary (`HIS-D2`).
- **Presentation (`Metro.Api`):**
  - `HistoryController` (`/api/v1/staff/history/*`): `[Authorize("Staff")]` on every endpoint (`NFR-SEC-02`).

## 2. Interfaces, Cross-Boundary Interactions, and Sequence

| Boundary | Interaction Type | Protocol / Contract (`CON-ARC-04`) | Failure Case & Handling |
| --- | :---: | --- | --- |
| `metro-web` -> `Metro.Api` (`/api/v1/staff/history/validations`, `/disruptions`, `/tickets`) | Synchronous | HTTP/JSON (`OpenAPI v1`, `[Authorize("Staff")]`) | `From > To` or span > 366 days -> `400`; anonymous -> `401`; `Passenger` -> `403`. |
| `metro-web` -> `Metro.Notifications` (`/api/v1/staff/history/notifications`, pending `Q-02`) | Synchronous | HTTP/JSON (`OpenAPI v1`, `[Authorize("Staff")]`) | `Metro.Notifications` down -> only notification history tab degrades (`NFR-AV-02`); core validation/disruption/ticket history still works (`NFR-AV-01`). |
| `Metro.Api` -> `PostgreSQL 16` | Synchronous | Dapper read queries + EF Core schedule version TX | Named volumes (`metro_dev_pgdata`, `metro_prod_pgdata`) ensure zero data loss across container recreation (`NFR-DATA-01`). |

```mermaid
sequenceDiagram
    participant S as Staff (metro-web)
    participant API as SchedulesController
    participant H as UpsertScheduleHandler
    participant DB as PostgreSQL (Schedule Versions)

    S->>API: PUT /api/v1/lines/{L1}/schedules (effectiveFrom=2026-11-30)
    API->>H: Send(UpsertScheduleCommand)
    H->>DB: BEGIN TX -> Update active Schedule V1 (EffectiveTo = 2026-11-29)
    H->>DB: Insert Schedule V2 (EffectiveFrom = 2026-11-30, EffectiveTo = null) -> COMMIT TX
    Note over DB: Past consultation/history for 2026-11-29 joins V1; 2026-11-30+ joins V2
```

## 3. Design Decisions, Alternatives Considered, Assumptions, and Unresolved Questions

| Decision Area | Chosen Design | Alternative Considered | Rationale | Status |
| --- | --- | --- | --- | --- |
| Schedule versioning (`HIS-D1`) | Effective date bounds `(EffectiveFrom, EffectiveTo?)` on `Schedule` | Clone concrete trip rows for every past calendar day | Works seamlessly with `NC-D1` computed trips and keeps DB size tiny while preserving 100% historical accuracy (`FR-HIS-03`) | Proposed — pending team review |
| Notification history location (`HIS-D2`) | Separate staff endpoint on `Metro.Notifications` | Sync HTTP aggregation call from `Metro.Api` to `Metro.Notifications` | Avoids coupling core history uptime to `Metro.Notifications` (`NFR-AV-01`, `CON-ARC-02`) | Unresolved (depends on `Q-02`, blocks `HIS-T05`) |
| Query range guardrails (`HIS-D3`) | `From <= To`, max `366` days, `pageSize <= 100` | Unbounded unpaginated queries | Prevents excessive DB scans and oversized HTTP responses | Proposed — pending team review |

## 4. Failure Handling, Security, and Consistency Considerations

- **Data durability (`NFR-DATA-01`):** `docker-compose.{yml,dev.yml,prod.yml}` mount persistent named volumes (`metro_*_pgdata:/var/lib/postgresql/data`); no `docker compose down -v` in deployment workflows.
- **No physical deletes on operational history:** Soft deactivation (`IsActive = false`) and disruption closing (`Status = Closed`) preserve referential integrity across all reports (`FR-HIS-02`).
- **Role enforcement (`NFR-SEC-02`):** Every reporting route carries `[Authorize("Staff")]`.
