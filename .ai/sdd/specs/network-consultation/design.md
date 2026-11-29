# Feature Design — `network-consultation` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/network-consultation/`
- **Traces to:** `FR-NET-01`, `FR-NET-02`, `FR-NET-03`, `NFR-AV-01`, `D-04`, `A-01`, `A-04`, `CON-ARC-04`

## 1. Architecture, Domain Entities, and Component Responsibilities

Follows Clean Architecture + CQRS read-path conventions (`.ai/steering/conventions.md`, `.ai/steering/principles.md` #5): all consultation operations are read-only and **must use Dapper query repositories** (never EF Core write models).

- **Domain (`Metro.Domain`):**
  - `Network/Entities/`: shared domain model with `network-maintenance` (`Stop`, `Line`, `LineStop`, `Schedule`, `ScheduledTripTemplate`, `TripStopTime`).
  - `Network/Enums/ServiceDayType.cs`: `Weekday`, `Saturday`, `Sunday` (pending `NC-D2` confirmation vs `A-01` holiday flag).
  - `Network/Services/ServiceDayResolver.cs`: pure domain service mapping `DateOnly` to `ServiceDayType`.
- **Application (`Metro.Application`):**
  - `Network/Queries/`:
    - `ListLinesQuery` (`FR-NET-01`, `FR-NET-01.1`)
    - `GetLineTripsByDateQuery(Guid LineId, DateOnly Date)` (`FR-NET-02`, `FR-NET-02.2`)
    - `GetStopTripsByDateQuery(Guid StopId, DateOnly Date)` (`FR-NET-02.1`)
    - `GetScheduledTripDetailQuery(Guid TripTemplateId, DateOnly Date)` (`FR-NET-03`)
  - `Network/Validators/`: FluentValidation checking non-empty `Guid` identifiers and valid `DateOnly` calendar dates (`400 Bad Request` on invalid format/date per `FR-NET-03.1`).
  - `Network/Handlers/`: call `INetworkQueryRepository`, wrap in `ApiResult<T>` (`Ok` or `NotFound` when line/stop/trip is missing or inactive).
  - `Network/ViewModels/`: explicit DTOs (`LineDto`, `OrderedStopDto`, `ScheduledTripSummaryDto`, `ScheduledTripDetailDto`, `StopTripDto`) reserving nullable `DisruptionSummary` (`disruptions`, `FR-NET-04`) and `OccupancyLevel` (`ticket-validation-occupancy`, `FR-OCC-03`) fields for non-breaking v1 extension.
- **Infrastructure (`Metro.Infrastructure.PostgreSQL.Dapper`):**
  - `Network/Repositories/NetworkQueryRepository.cs`: parameterized SQL filtering `IsActive = TRUE`, ordering line stops by `OrderIndex`, and ordering trips by departure/arrival time. Once `HIS-T02` (`FR-HIS-03`) adds schedule effective dates, queries filter `EffectiveFrom <= @Date AND (EffectiveTo IS NULL OR EffectiveTo >= @Date)`.
- **Presentation (`Metro.Api`):**
  - `LinesController` (`/api/v1/lines`), `StopsController` (`/api/v1/stops`), `TripsController` (`/api/v1/trips`): all read actions decorated with `[AllowAnonymous]` (`D-04`), returning `FromResult(...)`.

## 2. Interfaces, Cross-Boundary Interactions, and Sequence

| Boundary | Interaction Type | Protocol / Contract (`CON-ARC-04`) | Failure Case & Handling |
| --- | :---: | --- | --- |
| `metro-web` -> `Metro.Api` (`GET /api/v1/lines`, `/lines/{id}/trips`, `/stops/{id}/trips`, `/trips/{id}/{date}`) | Synchronous | HTTP/JSON (`OpenAPI v1`, `[AllowAnonymous]`) | Invalid date/Guid -> `400 Bad Request`; missing/inactive entity -> `404 Not Found`; DB outage -> `503`/`500` via `GlobalExceptionHandler`. |
| `Metro.Api` -> `PostgreSQL 16` (Dapper) | Synchronous | Parameterized SQL over Npgsql | Read-only query timeout fails fast; zero dependency on `RabbitMQ` or `Metro.Notifications` (`NFR-AV-01`). |

| Method & Route | Auth | Query / Route Params | Success | Errors |
| --- | --- | --- | --- | --- |
| `GET /api/v1/lines` | Anonymous (`D-04`) | — | `200 OK` (`LineDto[]` with ordered stops) | — |
| `GET /api/v1/lines/{lineId}/trips` | Anonymous (`D-04`) | `date=YYYY-MM-DD` (required) | `200 OK` (`ScheduledTripDetailDto[]`) | `400`, `404` |
| `GET /api/v1/stops/{stopId}/trips` | Anonymous (`D-04`) | `date=YYYY-MM-DD` (required) | `200 OK` (`StopTripDto[]`) | `400`, `404` |
| `GET /api/v1/trips/{tripTemplateId}/{date}` | Anonymous (`D-04`) | `date=YYYY-MM-DD` | `200 OK` (`ScheduledTripDetailDto`) | `400`, `404` |

```mermaid
sequenceDiagram
    participant V as Visitor / Passenger (metro-web)
    participant API as LinesController (Metro.Api)
    participant MED as MediatR + ValidationBehavior
    participant H as GetLineTripsByDateHandler
    participant R as NetworkQueryRepository (Dapper)
    participant DB as PostgreSQL

    V->>API: GET /api/v1/lines/{id}/trips?date=2026-11-30
    API->>MED: Send(GetLineTripsByDateQuery)
    MED->>MED: FluentValidation (valid Guid, valid DateOnly)
    MED->>H: Handle(query)
    H->>R: GetActiveLineAsync(lineId)
    R->>DB: SELECT ... WHERE Id = @Id AND IsActive = TRUE
    alt Line missing or inactive
        H-->>V: 404 Not Found
    else Line active
        H->>H: ServiceDayResolver.Resolve(date) -> Weekday
        H->>R: GetTripsByLineAndDayTypeAsync(lineId, Weekday, date)
        R->>DB: SELECT trips + ordered stop times
        H-->>V: 200 OK (trips ordered by departure time)
    end
```

## 3. Design Decisions, Alternatives Considered, Assumptions, and Unresolved Questions

| Decision Area | Chosen Design | Alternative Considered | Rationale | Status |
| --- | --- | --- | --- | --- |
| Scheduled trip representation (`NC-D1`) | Computed on read from `(ScheduledTripTemplate, DateOnly)` | Pre-generate concrete `ScheduledTrip` rows via daily cron job | Eliminates batch job failure modes and keeps timetable updates atomic; cross-feature key is `(tripTemplateId, date)` | Proposed — pending team confirmation |
| Read query technology | Dapper explicit SQL (`INetworkQueryRepository`) | EF Core `AsNoTracking()` queries | Enforces Principle #5 and supports sub-500 ms p95 latency (`NFR-PERF-01`) without write-model tracking overhead | Confirmed (`.ai/steering/principles.md`) |
| Holiday calendar (`NC-D2` vs `A-01`) | 3-value `ServiceDayType` (`Weekday`, `Saturday`, `Sunday`) | 4th `Holiday` enum + holiday date table | Simpler MVP; team must confirm whether Portuguese holidays require `Holiday` enum before `NET-T02` | Unresolved (`NC-D2`) |
| Past dates (`NC-Q2`) | Accept valid past dates; resolve effective schedule version once `HIS-T02` lands | Return `400 Bad Request` for past dates | Returning `400` would contradict `FR-HIS-03` historical trip consultation | Unresolved (`NC-Q2`) |

## 4. Failure Handling, Security, and Consistency Considerations

- **Fault isolation (`NFR-AV-01`):** Consultation handlers depend strictly on PostgreSQL; RabbitMQ and `Metro.Notifications` outages never affect response status or latency.
- **Public read-only surface (`D-04`):** Endpoints expose only active timetable data and never expose staff-only operational counts (`FR-OCC-02`) or user PII.
- **SQL injection defense:** All Dapper queries use parameterized `@LineId`, `@StopId`, `@Date` bindings; invalid dates are rejected before reaching SQL.
- **Extensibility hook:** Nullable fields for `DisruptionOverlay` (`FR-NET-04`) and `OccupancyLevel` (`FR-OCC-03`) avoid breaking OpenAPI v1 consumers as dependent features land.
