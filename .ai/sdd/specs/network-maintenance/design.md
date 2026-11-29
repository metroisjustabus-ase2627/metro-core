# Feature Design — `network-maintenance` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/network-maintenance/`
- **Traces to:** `FR-OPS-01`, `FR-OPS-02`, `FR-OPS-03`, `FR-OCC-04`, `NFR-SEC-02`

## 1. Architecture and Component Responsibilities

Follows Clean Architecture + CQRS write-path conventions (`.ai/steering/conventions.md`, `.ai/steering/principles.md`): all mutations go through MediatR `ValidationBehavior` -> Handler -> EF Core + `IUnityOfWork`.

- **Domain (`Metro.Domain`):**
  - `Network/Entities/Stop.cs`: `Id`, `Code` (unique), `Name`, `IsActive`.
  - `Network/Entities/Line.cs`: aggregate root holding `Code`, `Name`, `DefaultCapacity`, `IsActive`, and ordered `LineStop` collection. Domain invariant methods validate `>= 2` distinct active stops.
  - `Network/Entities/LineStop.cs`: `(LineId, StopId, OrderIndex)`.
  - `Network/Entities/Schedule.cs` & `ScheduledTripTemplate.cs`: `(LineId, ServiceDayType, CapacityOverride?, TripStopTime[])` enforcing strictly increasing `TimeOnly` values aligned with the line's stop sequence.
  - `Network/Repositories/`: `IStopRepository`, `ILineRepository`, `IScheduleRepository`.
- **Application (`Metro.Application`):**
  - `Network/Commands/`: `CreateStopCommand`, `UpdateStopCommand`, `DeactivateStopCommand`, `CreateLineCommand`, `UpdateLineCommand`, `DeactivateLineCommand`, `UpsertScheduleCommand`, `UpdateTripCapacityCommand`.
  - `Network/Validators/`: FluentValidation enforcing `>= 2` unique stops (`FR-OPS-03`), positive capacities (`FR-OCC-04`), and strictly increasing stop times (`FR-OPS-03`).
  - `Network/Handlers/`: execute transactional writes via `IUnityOfWork` (Begin -> Persist -> Commit / Rollback on failure).
- **Infrastructure (`Metro.Infrastructure.PostgreSQL`):**
  - EF Core entity configurations (`StopMap`, `LineMap`, `LineStopMap`, `ScheduleMap`, `ScheduledTripTemplateMap`, `TripStopTimeMap`) with unique indexes (`Stop.Code`, `Line.Code`, `(LineId, OrderIndex)`) and `CHECK ("DefaultCapacity" > 0)`.
  - EF Core migration adding network & schedule tables.
- **Presentation (`Metro.Api`):**
  - `[Authorize("Staff")]` write actions on `StopsController` (`/api/v1/stops`), `LinesController` (`/api/v1/lines`), and `SchedulesController` (`/api/v1/lines/{lineId}/schedules`), returning `FromResult(...)`.

## 2. Write Command Sequence

```mermaid
sequenceDiagram
    participant S as Staff (metro-web)
    participant API as LinesController (Metro.Api)
    participant MED as MediatR + ValidationBehavior
    participant H as CreateLineHandler
    participant UOW as EF Core + IUnityOfWork
    participant DB as PostgreSQL

    S->>API: POST /api/v1/lines (JWT Role=Staff)
    API->>API: [Authorize("Staff")] -> 401/403 if not Staff
    API->>MED: Send(CreateLineCommand)
    MED->>MED: FluentValidation (>= 2 stops, DefaultCapacity > 0)
    MED->>H: Handle(command)
    H->>DB: Verify all StopIds exist & IsActive == true
    alt Duplicate code or missing/inactive stop
        H-->>S: 409 Conflict / 400 Bad Request
    else Valid line
        H->>UOW: Begin -> Insert Line + LineStops -> Commit
        H-->>S: 201 Created {id}
    end
```

## 3. Security, Failure Handling, and Cross-Feature Hooks

- **Authorization (`NFR-SEC-02`):** `[Authorize("Staff")]` enforced at controller action level on all mutating routes.
- **Transactional consistency:** `IUnityOfWork` ensures partial writes (e.g., `Line` saved without its `LineStop` rows) never persist.
- **Outbox & Versioning hook:** `UpsertScheduleCommand` and `UpdateLineCommand` are designed to emit `NetworkChanged` to the Transactional Outbox (`disruptions` / `FR-OPS-04`) and close/open effective schedule versions (`history-reporting` / `FR-HIS-03`) once those modules are added.
