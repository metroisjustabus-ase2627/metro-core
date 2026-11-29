# Feature Design — `network-consultation` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/network-consultation/`
- **Traces to:** `FR-NET-01`, `FR-NET-02`, `FR-NET-03`, `D-04`, `A-01`, `A-04`, `CON-ARC-04`

## 1. Architecture and Component Responsibilities

Follows Clean Architecture + CQRS read-path conventions (`.ai/steering/conventions.md`, `.ai/steering/principles.md`): all consultation operations are read-only and **must use Dapper query repositories** (never EF Core write models).

- **Domain (`Metro.Domain`):**
  - `Network/Entities/Stop.cs`, `Line.cs`, `LineStop.cs`, `Schedule.cs`, `ScheduledTripTemplate.cs`, `TripStopTime.cs` (shared read contracts with `network-maintenance`).
  - `Network/Enums/ServiceDayType.cs` (`Weekday`, `Saturday`, `Sunday` per `NC-D2`).
  - `Network/Services/ServiceDayResolver.cs`: pure domain service mapping `DateOnly` to `ServiceDayType`.
- **Application (`Metro.Application`):**
  - `Network/Queries/`:
    - `ListLinesQuery` (`FR-NET-01`, `FR-NET-01.1`)
    - `GetLineTripsByDateQuery(Guid LineId, DateOnly Date)` (`FR-NET-02`, `FR-NET-02.2`)
    - `GetStopTripsByDateQuery(Guid StopId, DateOnly Date)` (`FR-NET-02.1`)
    - `GetScheduledTripDetailQuery(Guid TripTemplateId, DateOnly Date)` (`FR-NET-03`)
  - `Network/Validators/`: FluentValidation validators checking valid `Guid` identifiers and valid calendar dates (`400 Bad Request` on invalid format/date per `FR-NET-03.1`).
  - `Network/Handlers/`: invoke `INetworkQueryRepository` and return `ApiResult<T>` (`Ok` or `NotFound` when line/stop/trip is missing or inactive).
  - `Network/ViewModels/`: explicit DTOs (`LineDto`, `OrderedStopDto`, `ScheduledTripSummaryDto`, `ScheduledTripDetailDto`) with placeholders for disruption overlay (`disruptions` feature, `FR-NET-04`) and occupancy level (`ticket-validation-occupancy`, `FR-OCC-03`).
- **Infrastructure (`Metro.Infrastructure.PostgreSQL.Dapper`):**
  - `Network/Repositories/NetworkQueryRepository.cs`: explicit parameterized SQL queries filtering `IsActive = true`, sorting line stops by `OrderIndex` (`FR-NET-01`), and sorting trips by departure/arrival time (`FR-NET-02`).
- **Presentation (`Metro.Api`):**
  - `Controllers/LinesController.cs` (`/api/v1/lines`), `Controllers/StopsController.cs` (`/api/v1/stops`), `Controllers/TripsController.cs` (`/api/v1/trips`): all `[AllowAnonymous]` per `D-04`, inheriting `ApiController` and returning `FromResult(...)`.

## 2. API Contracts (OpenAPI, `CON-ARC-04`)

| Method & Route | Auth | Query / Route Params | Success | Errors |
| --- | --- | --- | --- | --- |
| `GET /api/v1/lines` | Anonymous (`D-04`) | — | `200 OK` (`LineDto[]` with ordered stops) | — |
| `GET /api/v1/lines/{lineId}/trips` | Anonymous (`D-04`) | `date=YYYY-MM-DD` (required) | `200 OK` (`ScheduledTripDetailDto[]`) | `400`, `404` |
| `GET /api/v1/stops/{stopId}/trips` | Anonymous (`D-04`) | `date=YYYY-MM-DD` (required) | `200 OK` (`StopTripDto[]`) | `400`, `404` |
| `GET /api/v1/trips/{tripTemplateId}/{date}` | Anonymous (`D-04`) | `date=YYYY-MM-DD` | `200 OK` (`ScheduledTripDetailDto`) | `400`, `404` |

## 3. Consultation Request Flow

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
        H->>R: GetTripsByLineAndDayTypeAsync(lineId, Weekday)
        R->>DB: SELECT trips + ordered stop times
        H-->>V: 200 OK (trips ordered by departure time)
    end
```

## 4. Design Decisions, Security, and Failure Handling

- **Computed trip identity (`NC-D1`):** Virtual scheduled trip ID `{tripTemplateId}/{date}` avoids pre-generating daily trip rows while giving `disruptions` and `ticket-validation-occupancy` a deterministic key.
- **No direct EF Core read coupling:** Keeping reads on Dapper satisfies Principle #5 and keeps consultation latency well below the `500 ms` p95 target (`NFR-PERF-01`).
- **Fault isolation (`NFR-AV-01`):** Consultation queries depend solely on PostgreSQL; they never call `RabbitMQ` or `Metro.Notifications`.
- **Extensibility hook for `FR-NET-04`:** ViewModels reserve nullable disruption metadata so the `disruptions` feature can enrich responses without breaking the v1 API contract.
