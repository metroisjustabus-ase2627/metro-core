# Feature Design — `tickets` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/tickets/`
- **Traces to:** `FR-TKT-01..06`, `FR-ACC-03`, `NFR-SEC-02`, `ADR-002`, `ADR-003`

## 1. Architecture, Domain Entities, and Component Responsibilities

- **Domain (`Metro.Domain`):**
  - `Tickets/Entities/TicketType.cs`: `Id`, `Name`, `Price (decimal)`, `ValidityDurationMinutes (int)`, `ConditionsOfUse`, `PermittedJourneys?` (`null` = unlimited), `IsOnSale (bool)`.
  - `Tickets/Entities/Ticket.cs`: `Id`, `TicketTypeId`, `TypeNameSnapshot`, `ConditionsOfUseSnapshot`, `ValidityDurationMinutesSnapshot`, `OwnerUserId`, `IdempotencyKey`, `RemainingJourneys?`, `PurchasedAtUtc`, `ActivatedAtUtc?`, `ValidFromUtc?`, `ExpiresAtUtc?`, `PersistedState` (`Active`, `Exhausted`, `Expired`), plus domain method `ResolveState(DateTime utcNow)` (`FR-TKT-06`) and `ConsumeJourney()` (no-op on `RemainingJourneys` when unlimited).
  - `Tickets/Repositories/`: `ITicketTypeRepository`, `ITicketRepository`.
- **Application (`Metro.Application`):**
  - `Tickets/Commands/`: `CreateTicketTypeCommand`, `UpdateTicketTypeCommand`, `WithdrawTicketTypeCommand`, `AcquireTicketCommand(Guid TicketTypeId, Guid OwnerUserId, string IdempotencyKey)`.
  - `Tickets/Queries/`: `ListTicketTypesQuery`, `ListMyTicketsQuery`, `GetMyTicketByIdQuery`.
  - `Tickets/Validators/`: `Price > 0`, `ValidityDurationMinutes > 0`, non-empty `IdempotencyKey` (max 128 chars), `PermittedJourneys > 0` when non-null.
  - `Tickets/Handlers/AcquireTicketHandler.cs`:
    1. Checks `(OwnerUserId, IdempotencyKey)` via Dapper -> if found, returns `ApiResult.Ok(existingTicket)` (`200 OK`).
    2. Loads `TicketType`; if missing -> `404 Not Found`; if `!IsOnSale` -> `409 Conflict`.
    3. Runs simulated payment approval (`D-01`), snapshots attributes (`TKT-D1`), and inserts `Ticket` inside `IUnityOfWork`.
    4. Catches PostgreSQL SQLSTATE `23505` on `UX_Ticket_Owner_IdempotencyKey` (concurrent race), re-fetches existing ticket, and returns `200 OK` (`FR-TKT-04`).
- **Infrastructure (`Metro.Infrastructure.PostgreSQL` & `Dapper`):**
  - `TicketTypeMap` & `TicketMap` with unique index `UX_Ticket_Owner_IdempotencyKey (OwnerUserId, IdempotencyKey)` and `CHECK ("Price" > 0 AND "ValidityDurationMinutes" > 0)`.
  - Dapper `TicketQueryRepository` for passenger wallet and on-sale ticket type listings.
- **Presentation (`Metro.Api`):**
  - `TicketTypesController` (`/api/v1/ticket-types`): `[Authorize("Authenticated")]` `GET`; `[Authorize("Staff")]` `POST`, `PUT /{id}`, `POST /{id}/withdraw`.
  - `TicketsController` (`/api/v1/tickets`): `[Authorize("Passenger")]` `POST /acquire` (reads `Idempotency-Key` header), `GET /mine`, `GET /{id}` (returns `403` when `ticket.OwnerUserId != callerId`, `404` if ticket does not exist).

## 2. Interfaces, Cross-Boundary Interactions, and Sequence

| Boundary | Interaction Type | Protocol / Contract (`CON-ARC-04`) | Failure Case & Handling |
| --- | :---: | --- | --- |
| `metro-web` -> `Metro.Api` (`/api/v1/ticket-types*`, `/api/v1/tickets*`) | Synchronous | HTTP/JSON (`OpenAPI v1`, JWT Bearer) | Missing/invalid `Idempotency-Key` -> `400`; withdrawn type -> `409`; other passenger's ticket -> `403`; retry -> `200` with same ticket ID. |
| `Metro.Api` -> `PostgreSQL 16` | Synchronous | EF Core (`IUnityOfWork`) + Dapper | Concurrent duplicate `POST /acquire` triggers SQLSTATE `23505`, caught and mapped to `200 OK` with existing ticket (`FR-TKT-04`). |
| `tickets` -> `ticket-validation-occupancy` | In-process domain boundary | Shared `Ticket` entity (`ValidFromUtc`, `ExpiresAtUtc`, `RemainingJourneys`, `ResolveState`) | Validation checks `[ValidFromUtc, ExpiresAtUtc]` cleanly without schema gaps. |

```mermaid
sequenceDiagram
    participant P as Passenger (metro-web)
    participant API as TicketsController
    participant H as AcquireTicketHandler
    participant DB as PostgreSQL (UX OwnerUserId + IdempotencyKey)

    P->>API: POST /api/v1/tickets/acquire [Header: Idempotency-Key=k1]
    API->>H: Send(AcquireTicketCommand)
    H->>DB: Query existing ticket by (OwnerUserId, k1)
    alt Ticket already exists (sequential retry)
        DB-->>H: Existing Ticket
        H-->>P: 200 OK (same TicketDto)
    else New request
        H->>DB: Verify TicketType exists and IsOnSale == true
        alt Withdrawn type
            H-->>P: 409 Conflict
        else On sale
            H->>H: SimulatedPayment.Approve() (D-01)
            H->>DB: BEGIN + INSERT Ticket + COMMIT
            alt Concurrent race hits SQLSTATE 23505
                DB-->>H: Unique constraint violation
                H->>DB: Re-read ticket by (OwnerUserId, k1)
                H-->>P: 200 OK (same TicketDto)
            else Inserted
                H-->>P: 201 Created (new TicketDto)
            end
        end
    end
```

## 3. Design Decisions, Alternatives Considered, Assumptions, and Unresolved Questions

| Decision Area | Chosen Design | Alternative Considered | Rationale | Status |
| --- | --- | --- | --- | --- |
| Snapshot on `Ticket` (`TKT-D1`) | Copy `TypeName`, `ValidityDurationMinutes`, `PermittedJourneys`, `ConditionsOfUse` at purchase | Join live `TicketType` row on every read/validation | Editing/withdrawing a `TicketType` would retroactively corrupt existing passengers' tickets (`FR-TKT-01`) | Proposed — pending team review |
| Idempotency enforcement (`TKT-D2`) | DB unique index `(OwnerUserId, IdempotencyKey)` + SQLSTATE `23505` catch | In-memory cache or check-then-insert only | In-memory cache loses state on restart; check-then-insert fails under concurrent double-clicks | Confirmed (`ADR-002`) |
| Duration granularity (`TKT-D4`) | `ValidityDurationMinutes` (`int > 0`) | `ValidityDurationDays` (`int`) | Supports hourly, 24-hour, and 30-day passes without restricting catalog | Proposed — pending team review |
| Cross-passenger lookup (`TKT-D3`) | `403 Forbidden` when ticket exists for another owner; `404` when non-existent | `404 Not Found` for both | Deterministic HTTP contract (`ISO 29148 C3`) aligned with `FR-ACC-03` tests | Proposed — pending team review |
| Validity start (`Q-01`) | Nullable `ActivatedAtUtc`, `ValidFromUtc`, `ExpiresAtUtc` on `Ticket` | Always compute `ExpiresAtUtc = PurchasedAtUtc + Duration` | Awaits team decision on `Q-01` (acquisition vs first validation for time-based passes) | Unresolved (`Q-01`, blocks `TKT-T06`) |

## 4. Failure Handling, Security, and Consistency Considerations

- **Ownership isolation (`FR-ACC-03`):** `OwnerUserId` is derived exclusively from JWT `ClaimTypes.Name`, never accepted from request payloads.
- **Concurrent retry safety (`FR-TKT-04`):** Both sequential retries (pre-check) and concurrent race clicks (SQLSTATE `23505` recovery) guarantee at most one ticket row per `(OwnerUserId, IdempotencyKey)`.
- **Fault isolation (`NFR-AV-01`):** Ticket acquisition and consultation depend strictly on PostgreSQL and succeed even when RabbitMQ or `Metro.Notifications` are stopped.
