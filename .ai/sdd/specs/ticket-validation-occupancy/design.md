# Feature Design — `ticket-validation-occupancy` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/ticket-validation-occupancy/`
- **Traces to:** `FR-VAL-01..04`, `FR-OCC-01..03`, `NFR-SEC-02`, `ADR-002`, `D-02`, `D-03`, `D-05`

## 1. Architecture, Domain Entities, and Component Responsibilities

- **Domain (`Metro.Domain`):**
  - `Validations/Entities/ValidationRecord.cs`: accepted validation (`Id`, `TicketId`, `TripTemplateId`, `TripDate`, `ValidatedAtUtc`) with unique index `UX_Validation_Ticket_Trip_Date (TicketId, TripTemplateId, TripDate)`.
  - `Validations/Entities/ValidationAttemptLog.cs`: append-only audit log (`Id`, `SubmittedTicketId`, `SubmittedTripTemplateId`, `TripDate`, `AttemptedAtUtc`, `Accepted`, `ReasonCode?`, `TicketTypeIdSnapshot?`, `LineIdSnapshot?`) stored **without** FK constraints on `SubmittedTicketId` so `unknown_ticket` attempts are logged cleanly (`VAL-D3`, `FR-HIS-01`).
  - `Occupancy/Entities/TripOccupancy.cs`: `(TripTemplateId, TripDate, OccupancyCount)` updated via atomic PostgreSQL SQL upsert (`ON CONFLICT DO UPDATE SET "OccupancyCount" = "TripOccupancy"."OccupancyCount" + 1`), avoiding lost updates under concurrent boardings without an optimistic retry loop.
  - `Occupancy/Services/OccupancyLevelCalculator.cs`: pure domain service computing `ratio = (double)occupancy / capacity` -> `Low` (`< 0.50`), `Medium` (`>= 0.50 && < 0.80`), `High` (`>= 0.80 && < 1.00`), `Full` (`>= 1.00`) (`FR-OCC-03`, `D-05`).
- **Application (`Metro.Application`):**
  - `Validations/Commands/ValidateTicketCommand(Guid TicketId, Guid TripTemplateId, DateOnly TripDate, DateTime TimestampUtc)`.
  - `Validations/Handlers/ValidateTicketHandler.cs`:
    1. Checks `UX_Validation_Ticket_Trip_Date` -> if exists, returns idempotent `Accepted = true, Duplicate = true` (`FR-VAL-04`).
    2. Loads `Ticket` and queries trip existence + cancellation (`IsTripCancelledQuery` from `disruptions`).
    3. Evaluates the 4 `FR-VAL-01` checks in deterministic order (`unknown_ticket` -> `trip_cancelled` -> `exhausted` -> `not_yet_valid` -> `expired`); on failure, persists rejected `ValidationAttemptLog` (`VAL-D3`) and returns `200 OK { accepted: false, reasonCode }` (`FR-VAL-03`).
    4. On success, opens `IUnityOfWork` transaction: inserts `ValidationRecord`, inserts accepted `ValidationAttemptLog`, calls `ticket.ConsumeJourney()` (no-op if unlimited), and executes atomic PostgreSQL upsert on `TripOccupancy`. If a concurrent duplicate hits SQLSTATE `23505` on `UX_Validation_Ticket_Trip_Date`, rolls back the transaction cleanly (zero double decrement, zero double occupancy increment) and returns `Accepted = true, Duplicate = true`.
  - `Occupancy/Queries/GetTripOccupancyForStaffQuery` (`FR-OCC-02`) + enriches `network-consultation` DTOs with `OccupancyLevel` (`FR-OCC-03`).
- **Infrastructure (`Metro.Infrastructure.PostgreSQL` & `Dapper`):**
  - EF Core `ValidationRecordMap` (`UX_Validation_Ticket_Trip_Date`), `ValidationAttemptLogMap` (indexed on `(AttemptedAtUtc, LineIdSnapshot, TicketTypeIdSnapshot)` for `FR-HIS-01`), `TripOccupancyMap` (PK `(TripTemplateId, TripDate)`).
  - Repository method executing atomic `INSERT INTO "TripOccupancy" ... ON CONFLICT ("TripTemplateId", "TripDate") DO UPDATE SET "OccupancyCount" = "TripOccupancy"."OccupancyCount" + 1`.
- **Presentation (`Metro.Api`):**
  - `ValidationsController`: `POST /api/v1/validations` `[Authorize("Staff")]` (`VAL-D2`).
  - `OccupancyController`: `GET /api/v1/staff/trips/{tripTemplateId}/{date}/occupancy` `[Authorize("Staff")]` (`NFR-SEC-02`).

## 2. Interfaces, Cross-Boundary Interactions, and Sequence

| Boundary | Interaction Type | Protocol / Contract (`CON-ARC-04`) | Failure Case & Handling |
| --- | :---: | --- | --- |
| `metro-web` -> `Metro.Api` (`POST /api/v1/validations`, `GET /api/v1/staff/trips/{id}/{date}/occupancy`) | Synchronous | HTTP/JSON (`OpenAPI v1`, `[Authorize("Staff")]`) | Business rejection -> `200 OK {accepted: false, reasonCode}`; unknown trip on occupancy query -> `404`; unauthorized -> `401`/`403`. |
| `Metro.Api` -> `PostgreSQL 16` | Synchronous | Single ACID TX (`ValidationRecord` + `Ticket` + atomic `TripOccupancy` upsert) | Duplicate race (`23505`) rolls back entire TX so journey and occupancy never double-count (`FR-VAL-04`). |
| `ticket-validation-occupancy` -> `disruptions` / `tickets` / `network-maintenance` | In-process modular calls | Domain entities & Dapper read queries | Zero dependency on `RabbitMQ` or `Metro.Notifications` (`NFR-AV-01`). |

```mermaid
sequenceDiagram
    participant VAL as Simulated Validator (metro-web)
    participant API as ValidationsController
    participant H as ValidateTicketHandler
    participant DB as PostgreSQL (Validation + Ticket + TripOccupancy)

    VAL->>API: POST /api/v1/validations {ticketId, tripId, date, timestampUtc}
    API->>H: Send(ValidateTicketCommand)
    H->>DB: Check UX (ticketId, tripId, date)
    alt Already validated on this trip (FR-VAL-04)
        H-->>VAL: 200 OK {accepted: true, duplicate: true}
    else Not yet validated
        H->>DB: Load Ticket + Check Trip Exists/Cancelled (FR-VAL-01)
        alt Any of 4 checks fails (FR-VAL-03)
            H->>DB: Insert ValidationAttemptLog (raw IDs, ReasonCode)
            H-->>VAL: 200 OK {accepted: false, reasonCode}
        else All 4 checks pass
            H->>DB: BEGIN TX -> Insert ValidationRecord + AttemptLog -> Ticket.ConsumeJourney() -> Atomic Upsert TripOccupancy -> COMMIT
            alt Concurrent duplicate hits SQLSTATE 23505
                H->>DB: ROLLBACK TX
                H-->>VAL: 200 OK {accepted: true, duplicate: true}
            else Committed
                H-->>VAL: 200 OK {accepted: true, duplicate: false, remainingJourneys}
            end
        end
    end
```

## 3. Design Decisions, Alternatives Considered, Assumptions, and Unresolved Questions

| Decision Area | Chosen Design | Alternative Considered | Rationale | Status |
| --- | --- | --- | --- | --- |
| Occupancy concurrency (`FR-OCC-01`) | Atomic PostgreSQL `INSERT ... ON CONFLICT DO UPDATE SET OccupancyCount = OccupancyCount + 1` | EF Core read-modify-write + `RowVersion` optimistic retry loop | Single atomic SQL statement eliminates lost updates and retry complexity under concurrent boardings | Proposed — pending team review |
| Rejected attempt logging (`VAL-D3`) | Separate `ValidationAttemptLog` table with raw `SubmittedTicketId`/`SubmittedTripTemplateId` (no FK) | Store rejected rows inside `ValidationRecord` or require FK | Keeps `ValidationRecord` strictly accepted-only (`FR-VAL-03`) while logging `unknown_ticket` counts for `FR-HIS-01` | Proposed — pending team review |
| Full-bus behavior (`VAL-D1`) | Allow validation at `>= 100%`, clamp `AvailableCapacity = max(0, Capacity - Occupancy)` | Reject validation with a 5th `bus_full` code | `FR-VAL-01` defines exactly 4 conditions and `FR-OCC-02` anticipates `occupancy > capacity` | Proposed — pending team review |
| Validator auth (`VAL-D2`) | `[Authorize("Staff")]` | Anonymous or separate `Validator` role | Prevents passenger/public tampering while staying within canonical 2-role model (`ADR-003`) | Proposed — pending team review |
| Pass first-use activation (`Q-01`) | Deferred to `VAL-T06` once team confirms `Q-01` | Hardcode activation on first use now | Avoids silently deciding unresolved open questions before team sign-off | Unresolved (`Q-01`, blocks `VAL-T06`) |

## 4. Failure Handling, Security, and Consistency Considerations

- **Concurrent duplicate submission (`FR-VAL-04`):** `UX_Validation_Ticket_Trip_Date` catches simultaneous identical submissions via SQLSTATE `23505`, rolling back both journey consumption and occupancy increment.
- **Fault isolation (`NFR-AV-01`):** Validation and occupancy queries operate solely against PostgreSQL and continue normally while RabbitMQ or `Metro.Notifications` are offline.
- **Information boundary (`FR-OCC-03`):** Passenger consultation DTOs expose only `OccupancyLevel`, never raw `Occupancy` or `Capacity` integers.
