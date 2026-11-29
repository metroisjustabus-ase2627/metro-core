# Feature Design — `ticket-validation-occupancy` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/ticket-validation-occupancy/`
- **Traces to:** `FR-VAL-01..04`, `FR-OCC-01..03`, `ADR-002`, `D-02`, `D-03`, `D-05`

## 1. Architecture and Component Responsibilities

- **Domain (`Metro.Domain`):**
  - `Validations/Entities/ValidationRecord.cs`: accepted validation (`Id`, `TicketId`, `TripTemplateId`, `TripDate`, `ValidatedAt`) with unique constraint on `(TicketId, TripTemplateId, TripDate)`.
  - `Validations/Entities/ValidationAttemptLog.cs`: audit log for both accepted and rejected attempts (`ReasonCode`), supporting `FR-HIS-01` without inflating occupancy.
  - `Occupancy/Entities/TripOccupancy.cs`: `(TripTemplateId, TripDate, OccupancyCount, RowVersion)` for optimistic/atomic concurrency control (`FR-OCC-01`).
  - `Occupancy/Services/OccupancyLevelCalculator.cs`: maps `(occupancy, capacity)` -> `Low` (`<50%`), `Medium` (`50–79%`), `High` (`80–99%`), `Full` (`>=100%`) (`FR-OCC-03`, `D-05`).
- **Application (`Metro.Application`):**
  - `Validations/Commands/ValidateTicketCommand(Guid TicketId, Guid TripTemplateId, DateOnly TripDate, DateTime Timestamp)`.
  - `Validations/Handlers/ValidateTicketHandler.cs`:
    1. Checks if `(TicketId, TripTemplateId, TripDate)` already exists -> returns idempotent `Accepted = true, AlreadyValidated = true` (`FR-VAL-04`).
    2. Queries trip existence + cancellation status (`disruptions`) and loads `Ticket`.
    3. Evaluates the 4 `FR-VAL-01` checks; on failure, writes `ValidationAttemptLog` (if ticket/trip valid) and returns rejection `ReasonCode` (`FR-VAL-03`).
    4. On success, opens `IUnityOfWork` transaction: inserts `ValidationRecord`, decrements `Ticket.RemainingJourneys` (marking `Exhausted` if `0`), and atomically increments `TripOccupancy.OccupancyCount` (`INSERT ... ON CONFLICT DO UPDATE SET OccupancyCount = OccupancyCount + 1`).
  - `Occupancy/Queries/GetTripOccupancyForStaffQuery` (`FR-OCC-02`) + enriches `network-consultation` DTOs with `OccupancyLevel` (`FR-OCC-03`).
- **Infrastructure (`Metro.Infrastructure.PostgreSQL` & `Dapper`):**
  - EF Core `ValidationRecordMap` with `UX_Validation_Ticket_Trip_Date (TicketId, TripTemplateId, TripDate)`.
  - Atomic PostgreSQL upsert on `TripOccupancy` preventing lost updates under concurrent boarding validations.
- **Presentation (`Metro.Api`):**
  - `ValidationsController` (`POST /api/v1/validations` `[Authorize("Staff")]` per `VAL-D2`).
  - `OccupancyController` (`GET /api/v1/staff/trips/{tripId}/{date}/occupancy` `[Authorize("Staff")]`).

## 2. Atomic Validation + Occupancy Sequence (`ADR-002`)

```mermaid
sequenceDiagram
    participant VAL as Simulated Validator (metro-web)
    participant API as ValidationsController
    participant H as ValidateTicketHandler
    participant DB as PostgreSQL (Validation + Ticket + TripOccupancy)

    VAL->>API: POST /api/v1/validations {ticketId, tripId, date, timestamp}
    API->>H: Send(ValidateTicketCommand)
    H->>DB: Check UX (ticketId, tripId, date)
    alt Already validated on this trip (FR-VAL-04)
        H-->>VAL: 200 OK {accepted: true, duplicate: true}
    else Not yet validated
        H->>DB: Load Ticket + Check Trip Cancelled (FR-VAL-01)
        alt Any of 4 checks fails (FR-VAL-03)
            H->>DB: Insert ValidationAttemptLog (ReasonCode)
            H-->>VAL: 200 OK {accepted: false, reasonCode}
        else All 4 checks pass
            H->>DB: BEGIN TX -> Insert ValidationRecord -> Ticket.ConsumeJourney() -> Atomic Increment TripOccupancy -> COMMIT
            H-->>VAL: 200 OK {accepted: true, remainingJourneys}
        end
    end
```

## 3. Concurrency and Consistency Controls

- **Concurrent duplicate submission (`FR-VAL-04`):** If two concurrent requests pass the pre-check simultaneously for the same `(TicketId, TripTemplateId, TripDate)`, `UX_Validation_Ticket_Trip_Date` triggers SQLSTATE `23505`; the handler rolls back the transaction (preventing double journey decrement and double occupancy increment!) and returns the idempotent duplicate result.
- **Concurrent different tickets on the same trip (`FR-OCC-01`):** Atomic `OccupancyCount = OccupancyCount + 1` SQL update avoids read-modify-write lost updates when two passengers board the same bus simultaneously.
