# Feature Design — `disruptions` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/disruptions/`
- **Traces to:** `FR-DIS-01`, `FR-DIS-02`, `FR-DIS-03`, `FR-NET-04`, `FR-OPS-04`, `ADR-002`

## 1. Architecture and Component Responsibilities

- **Domain (`Metro.Domain`):**
  - `Disruptions/Entities/Disruption.cs`: `Id`, `Type` (`Delay`, `Cancellation`, `Diversion`, `Other`), `Scope` (`Line`, `Stop`, `Trip`, `PeriodOnLine`), `TargetLineId?`, `TargetStopId?`, `TargetTripTemplateId?`, `TargetDate?`, `StartsAt`, `EndsAt`, `DelayMinutes?`, `Description`, `Status` (`Active`, `Closed`), `CreatedAt`, `ClosedAt?`.
  - `Messaging/OutboxMessage.cs`: shared transactional outbox entity (`MessageId`, `EventType`, `SchemaVersion`, `CorrelationId`, `PayloadJson`, `OccurredAt`, `PublishedAt?`).
  - `Disruptions/Services/DisruptionOverlayService.cs`: pure domain service computing effective delay, cancellation, and skipped stops for a trip on a date.
- **Application (`Metro.Application`):**
  - `Disruptions/Commands/`: `CreateDisruptionCommand`, `UpdateDisruptionCommand`, `CloseDisruptionCommand`.
  - `Disruptions/Queries/`: `ListActiveDisruptionsQuery`, `IsTripCancelledQuery` (consumed by `ticket-validation-occupancy`).
  - `Disruptions/Validators/`: require `StartsAt < EndsAt`, matching target IDs for the chosen `Scope`, `DelayMinutes > 0` iff `Type == Delay`.
  - `Disruptions/Handlers/`: persist `Disruption` and `OutboxMessage` (`DisruptionChanged` v1) atomically via `IUnityOfWork` (`ADR-002`).
  - Also enriches `network-consultation` query handlers (`GetLineTripsByDateHandler`, `GetStopTripsByDateHandler`, `GetScheduledTripDetailHandler`) via `DisruptionOverlayService` (`FR-NET-04`).
- **Infrastructure (`Metro.Infrastructure.PostgreSQL` & `Dapper`):**
  - EF Core `DisruptionMap` and `OutboxMessageMap` + migration.
  - Dapper `DisruptionQueryRepository` for fast active-disruption lookups during public consultation.
- **Presentation (`Metro.Api`):**
  - `DisruptionsController` (`/api/v1/disruptions`): `[AllowAnonymous]` `GET /active`; `[Authorize("Staff")]` `POST`, `PUT /{id}`, `POST /{id}/close`.

## 2. Atomic Disruption + Outbox Sequence (`ADR-002`)

```mermaid
sequenceDiagram
    participant S as Staff (metro-web)
    participant API as DisruptionsController
    participant H as CreateDisruptionHandler
    participant UOW as EF Core + IUnityOfWork
    participant DB as PostgreSQL (Disruption + Outbox)

    S->>API: POST /api/v1/disruptions (Staff JWT)
    API->>H: Send(CreateDisruptionCommand)
    H->>UOW: BeginTransaction()
    H->>DB: INSERT Disruption (Status=Active)
    H->>DB: INSERT OutboxMessage (DisruptionChanged v1, CorrelationId)
    H->>UOW: Commit()
    H-->>S: 201 Created {id}
    Note over DB: Background OutboxRelay publishes to RabbitMQ later without blocking Staff response
```

## 3. Consistency, Failure Handling, and Security

- **Broker isolation (`NFR-AV-01`):** `CreateDisruptionHandler` commits only to PostgreSQL; if RabbitMQ is offline, the disruption still saves and immediately appears in `network-consultation`, while the `OutboxMessage` stays queued until RabbitMQ recovers.
- **Validation guardrails:** Closing an already-closed disruption returns `409 Conflict` (no duplicate closing event).
