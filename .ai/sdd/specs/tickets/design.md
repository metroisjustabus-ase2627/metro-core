# Feature Design — `tickets` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/tickets/`
- **Traces to:** `FR-TKT-01..06`, `FR-ACC-03`, `NFR-SEC-02`, `ADR-002`

## 1. Architecture and Component Responsibilities

- **Domain (`Metro.Domain`):**
  - `Tickets/Entities/TicketType.cs`: `Id`, `Name`, `Price`, `ValidityDurationDays`, `ConditionsOfUse`, `PermittedJourneys?` (`null` = unlimited), `IsOnSale`.
  - `Tickets/Entities/Ticket.cs`: `Id`, `TicketTypeId`, `TypeNameSnapshot`, `OwnerUserId`, `IdempotencyKey`, `RemainingJourneys?`, `PurchasedAt`, `ActivatedAt?`, `ExpiresAt?`, `PersistedState` (`Active`, `Exhausted`, `Expired`) + `ResolveState(DateTime utcNow)` domain method (`FR-TKT-06`).
  - `Tickets/Repositories/`: `ITicketTypeRepository`, `ITicketRepository`.
- **Application (`Metro.Application`):**
  - `Tickets/Commands/`: `CreateTicketTypeCommand`, `UpdateTicketTypeCommand`, `WithdrawTicketTypeCommand`, `AcquireTicketCommand(Guid TicketTypeId, Guid CallerUserId, string IdempotencyKey)`.
  - `Tickets/Queries/`: `ListTicketTypesQuery`, `ListMyTicketsQuery`, `GetMyTicketByIdQuery`.
  - `Tickets/Validators/`: positive `Price`, non-empty `IdempotencyKey` (from `Idempotency-Key` HTTP header), `PermittedJourneys > 0` when specified.
  - `Tickets/Handlers/AcquireTicketHandler.cs`: checks `(CallerUserId, IdempotencyKey)` via Dapper; if not found, inserts `Ticket` inside `IUnityOfWork` catching PostgreSQL unique violation `23505` to re-fetch and return the existing ticket cleanly (`FR-TKT-04`).
- **Infrastructure (`Metro.Infrastructure.PostgreSQL` & `Dapper`):**
  - `TicketTypeMap` & `TicketMap` with unique index `IX_Ticket_Owner_IdempotencyKey (OwnerUserId, IdempotencyKey)` and `CHECK ("Price" > 0)`.
  - Dapper `TicketQueryRepository` for passenger wallet and ticket type listings.
- **Presentation (`Metro.Api`):**
  - `TicketTypesController` (`/api/v1/ticket-types`): `[Authorize("Authenticated")]` `GET`, `[Authorize("Staff")]` `POST`/`PUT`/`POST /{id}/withdraw`.
  - `TicketsController` (`/api/v1/tickets`): `[Authorize("Passenger")]` `POST /acquire` (requires `Idempotency-Key` header), `GET /mine`, `GET /{id}` (ownership check `FR-ACC-03`).

## 2. Idempotent Acquisition Sequence (`ADR-002`, `FR-TKT-04`)

```mermaid
sequenceDiagram
    participant P as Passenger (metro-web)
    participant API as TicketsController
    participant H as AcquireTicketHandler
    participant DB as PostgreSQL (UX OwnerId + IdempotencyKey)

    P->>API: POST /api/v1/tickets/acquire [Header: Idempotency-Key=k1]
    API->>H: Send(AcquireTicketCommand)
    H->>DB: Query existing ticket by (UserId, k1)
    alt Ticket already exists (retry)
        DB-->>H: Existing Ticket
        H-->>P: 200 OK (same TicketDto)
    else New request
        H->>H: SimulatedPayment.Approve() (D-01)
        H->>DB: BEGIN + INSERT Ticket + COMMIT
        alt Concurrent race hits SQLSTATE 23505
            DB-->>H: Unique constraint violation
            H->>DB: Re-read ticket by (UserId, k1)
            H-->>P: 200 OK (same TicketDto)
        else Inserted
            H-->>P: 201 Created (new TicketDto)
        end
    end
```

## 3. Security and Consistency Considerations

- **Concurrent retry safety:** Both sequential retries (pre-check) and parallel race clicks (catching SQLSTATE `23505`) guarantee `FR-TKT-04`.
- **Ownership isolation (`FR-ACC-03`):** `OwnerUserId` is derived strictly from JWT `ClaimTypes.Name`, never from the request body.
