# Feature Design — `network-maintenance` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/network-maintenance/`
- **Traces to:** `FR-OPS-01`, `FR-OPS-02`, `FR-OPS-03`, `FR-OCC-04`, `NFR-SEC-02`

## 1. Architecture, Domain Entities, and Component Responsibilities

Follows Clean Architecture + CQRS write-path conventions (`.ai/steering/conventions.md`, `.ai/steering/principles.md` #5): all mutations execute via MediatR `ValidationBehavior` -> Handler -> EF Core + `IUnityOfWork`.

- **Domain (`Metro.Domain`):**
  - `Network/Entities/Stop.cs`: `Id`, `Code` (unique), `Name`, `IsActive`.
  - `Network/Entities/Line.cs`: aggregate root holding `Id`, `Code` (unique), `Name`, `DefaultCapacity`, `IsActive`, and ordered `LineStop` collection. Domain invariants enforce `>= 2` distinct active stops and `DefaultCapacity > 0`.
  - `Network/Entities/LineStop.cs`: `(LineId, StopId, OrderIndex)` with contiguous 1-based ordering (`OPS-D2`).
  - `Network/Entities/Schedule.cs` & `ScheduledTripTemplate.cs`: `(LineId, ServiceDayType, CapacityOverride?, TripStopTime[])` enforcing strictly increasing `TimeOnly` values (`t[i] > t[i-1]`) aligned with the line's stops, plus `GetEffectiveCapacity(int lineDefaultCapacity)`.
  - `Network/Repositories/`: `IStopRepository`, `ILineRepository`, `IScheduleRepository`.
- **Application (`Metro.Application`):**
  - `Network/Commands/`: `CreateStopCommand`, `UpdateStopCommand`, `DeactivateStopCommand`, `CreateLineCommand`, `UpdateLineCommand`, `DeactivateLineCommand`, `UpsertScheduleCommand`, `UpdateTripCapacityCommand`.
  - `Network/Validators/`: FluentValidation enforcing `>= 2` distinct stops (`FR-OPS-03`), positive capacities (`FR-OCC-04`), and strictly increasing stop times (`FR-OPS-03`).
  - `Network/Handlers/`: execute transactional writes via `IUnityOfWork` (Begin -> Persist -> Commit / Rollback on failure).
- **Infrastructure (`Metro.Infrastructure.PostgreSQL`):**
  - EF Core entity configurations (`StopMap`, `LineMap`, `LineStopMap`, `ScheduleMap`, `ScheduledTripTemplateMap`, `TripStopTimeMap`) with unique indexes (`Stop.Code`, `Line.Code`, `(LineId, OrderIndex)`) and `CHECK ("DefaultCapacity" > 0)` / `CHECK ("CapacityOverride" IS NULL OR "CapacityOverride" > 0)`.
  - EF Core migration adding network & schedule tables.
- **Presentation (`Metro.Api`):**
  - `[Authorize("Staff")]` write actions on `StopsController` (`/api/v1/stops`), `LinesController` (`/api/v1/lines`), and `SchedulesController` (`/api/v1/lines/{lineId}/schedules`), returning `FromResult(...)`.

## 2. Interfaces, Cross-Boundary Interactions, and Sequence

| Boundary | Interaction Type | Protocol / Contract (`CON-ARC-04`) | Failure Case & Handling |
| --- | :---: | --- | --- |
| `metro-web` -> `Metro.Api` (`POST/PUT/DELETE` `/api/v1/stops`, `/lines`, `/lines/{id}/schedules`) | Synchronous | HTTP/JSON (`OpenAPI v1`, `[Authorize("Staff")]`) | Invalid stops/times -> `400 Bad Request`; duplicate code -> `409 Conflict`; anonymous -> `401`; `Passenger` -> `403`. |
| `Metro.Api` -> `PostgreSQL 16` (EF Core) | Synchronous | ACID transaction via `IUnityOfWork` | Partial writes rolled back atomically; DB unique/check constraints guard against races. |
| `network-maintenance` -> `disruptions` Outbox (`FR-OPS-04`) | Asynchronous (extension hook) | `OutboxMessage` (`NetworkChanged` v1) in same TX | Added in `DIS-T06`; broker outage never blocks staff schedule writes (`NFR-AV-01`). |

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
    MED->>MED: FluentValidation (>= 2 distinct stops, DefaultCapacity > 0)
    MED->>H: Handle(command)
    H->>DB: Verify all StopIds exist & IsActive == true
    alt Missing or inactive stop
        H-->>S: 400 Bad Request
    else Duplicate line code
        H-->>S: 409 Conflict
    else Valid line
        H->>UOW: Begin -> Insert Line + LineStops -> Commit
        H-->>S: 201 Created {id}
    end
```

## 3. Design Decisions, Alternatives Considered, Assumptions, and Unresolved Questions

| Decision Area | Chosen Design | Alternative Considered | Rationale | Status |
| --- | --- | --- | --- | --- |
| Deactivation (`OPS-D1`) | Soft deactivation (`IsActive = false`) | Physical `DELETE` rows | Hard delete breaks foreign keys in historical disruptions, validations, and schedules (`FR-HIS-02`, `FR-HIS-03`) | Proposed — pending team review |
| Stop time monotonicity (`OPS-D2`) | Strictly increasing (`t[i] > t[i-1]`) | Non-decreasing (`>=`) | Two distinct bus stops cannot be reached in 0 minutes; matches `FR-OPS-03` ("times do not increase") | Proposed — pending team review |
| Capacity default (`OPS-A1`) | Mandatory `DefaultCapacity > 0` on line creation | Nullable default falling back to constant `50` | Avoids silent magic numbers on trip capacity reports (`FR-OCC-02`) | Unresolved (`OPS-A1`, blocks `OPS-T04`) |
| Holiday day type (`NC-D2` vs `A-01`) | Align enum with `network-consultation` (`Weekday`, `Saturday`, `Sunday`, optional `Holiday`) | Independent enum in maintenance | Must share one canonical `ServiceDayType` enum in `Metro.Domain` | Unresolved (`NC-D2`, blocks `OPS-T02`) |

## 4. Failure Handling, Security, and Consistency Considerations

- **Authorization (`NFR-SEC-02`):** `[Authorize("Staff")]` enforced at controller action level on every mutating route; server-side JWT role claim is sole authority (Principle #8).
- **Transactional atomicity:** `IUnityOfWork` guarantees `Line` + `LineStop[]` and `Schedule` + `ScheduledTripTemplate[]` + `TripStopTime[]` commit or roll back as a single ACID unit.
- **Cross-feature hooks:** `UpsertScheduleHandler` and `UpdateLineHandler` expose clean extension points for `FR-OPS-04` (`NetworkChanged` outbox record in `DIS-T06`) and `FR-HIS-03` (effective-date schedule versioning in `HIS-T02`).
