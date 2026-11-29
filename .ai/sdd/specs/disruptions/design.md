# Feature Design — `disruptions` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/disruptions/`
- **Traces to:** `FR-DIS-01`, `FR-DIS-02`, `FR-DIS-03`, `FR-NET-04`, `FR-OPS-04`, `NFR-SEC-02`, `ADR-002`

## 1. Architecture, Domain Entities, and Component Responsibilities

- **Domain (`Metro.Domain`):**
  - `Disruptions/Entities/Disruption.cs`: `Id`, `Type` (`Delay`, `Cancellation`, `Diversion`, `Other`), `Scope` (`Line`, `Stop`, `Trip`, `PeriodOnLine`), `TargetLineId?`, `TargetTripTemplateId?`, `TargetDate?`, `StartsAtUtc`, `EndsAtUtc`, `DelayMinutes?`, `Description`, `Status` (`Active`, `Closed`), `CreatedAtUtc`, `ClosedAtUtc?`, and navigation `AffectedStops` (`DisruptionAffectedStop[]` supporting 1..N skipped/affected stops per `DIS-D1` and `DisruptionChangedEventV1.StopIds[]`).
  - `Disruptions/Entities/DisruptionAffectedStop.cs`: `(DisruptionId, StopId)` join entity for `Stop`-scoped disruptions and multi-stop `Diversion` skipped stops (`FR-NET-04`).
  - `Messaging/OutboxMessage.cs`: shared transactional outbox entity (`MessageId`, `EventType`, `SchemaVersion`, `CorrelationId`, `PayloadJson`, `OccurredAtUtc`, `PublishedAtUtc?`).
  - `Disruptions/Services/DisruptionOverlayService.cs`: pure domain service computing effective trip status (`IsCancelled`, `EffectiveDelayMinutes`, `SkippedStopIds[]`, `ActiveDisruptions[]`) for a scheduled trip on a date (`Europe/Lisbon`, `A-04`), enforcing `DIS-D2` delay precedence (`Trip` > `Stop` > `Line` > `PeriodOnLine`; `max(DelayMinutes)` within same scope).
- **Application (`Metro.Application`):**
  - `Disruptions/Commands/`: `CreateDisruptionCommand`, `UpdateDisruptionCommand`, `CloseDisruptionCommand`.
  - `Disruptions/Queries/`: `ListActiveDisruptionsQuery`, `IsTripCancelledQuery` (consumed by `ticket-validation-occupancy`).
  - `Disruptions/Validators/`: require `StartsAtUtc < EndsAtUtc`, scope-specific required targets (`Line`/`PeriodOnLine` -> `TargetLineId`; `Stop` -> `AffectedStopIds.Count >= 1`; `Trip` -> `TargetTripTemplateId` + `TargetDate`; `Diversion` -> `AffectedStopIds.Count >= 1`), and `DelayMinutes > 0` iff `Type == Delay` (else `null`).
  - `Disruptions/Handlers/`: persist `Disruption` (+ `AffectedStops`) and `OutboxMessage` (`DisruptionChanged` v1 carrying `LineId`, `StopIds[]`, `TripTemplateIds[]`, `ChangeKind`, `DelayDeltaMinutes`) atomically via `IUnityOfWork` (`ADR-002`).
  - Extends `network-maintenance` handlers (`UpdateLineHandler`, `DeactivateLineHandler`, `DeactivateStopHandler`, `UpsertScheduleHandler`) to write `NetworkChanged` v1 `OutboxMessage` inside the same transaction (`FR-OPS-04`).
  - Enriches `network-consultation` query handlers (`GetLineTripsByDateHandler`, `GetStopTripsByDateHandler`, `GetScheduledTripDetailHandler`) via `DisruptionOverlayService` (`FR-NET-04`).
- **Infrastructure (`Metro.Infrastructure.PostgreSQL` & `Dapper`):**
  - EF Core `DisruptionMap`, `DisruptionAffectedStopMap`, `OutboxMessageMap` + migration (`timestamptz` columns for UTC timestamps).
  - Dapper `DisruptionQueryRepository` for active-disruption lookups during public consultation and `IsTripCancelledQuery`.
- **Presentation (`Metro.Api`):**
  - `DisruptionsController` (`/api/v1/disruptions`): `[AllowAnonymous]` `GET /active`; `[Authorize("Staff")]` `POST`, `PUT /{id}`, `POST /{id}/close`.

## 2. Interfaces, Cross-Boundary Interactions, and Sequence

| Boundary | Interaction Type | Protocol / Contract (`CON-ARC-04`) | Failure Case & Handling |
| --- | :---: | --- | --- |
| `metro-web` -> `Metro.Api` (`/api/v1/disruptions*`) | Synchronous | HTTP/JSON (`OpenAPI v1`) | Invalid scope/interval/delay -> `400`; double-close -> `409 Conflict`; anonymous/Passenger write -> `401`/`403`. |
| `Metro.Api` -> `PostgreSQL 16` | Synchronous | ACID TX (`Disruption` + `OutboxMessage`) | Rollback prevents orphan disruption without outbox event or vice versa (`NFR-CON-01`). |
| `OutboxMessage` -> `OutboxRelay` -> `RabbitMQ` -> `Metro.Notifications` | Asynchronous (outbox) | AMQP `DisruptionChangedEventV1` / `NetworkChangedEventV1` | Broker or notifications outage queues rows in PostgreSQL without failing staff requests (`NFR-AV-01`, `NFR-REL-03`). |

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
    H->>DB: INSERT Disruption + DisruptionAffectedStops (Status=Active)
    H->>DB: INSERT OutboxMessage (DisruptionChanged v1, CorrelationId)
    H->>UOW: Commit()
    H-->>S: 201 Created {id}
    Note over DB: OutboxRelay publishes to RabbitMQ asynchronously without blocking Staff response
```

## 3. Design Decisions, Alternatives Considered, Assumptions, and Unresolved Questions

| Decision Area | Chosen Design | Alternative Considered | Rationale | Status |
| --- | --- | --- | --- | --- |
| Event durability (`FR-OPS-04`, `ADR-002`) | Transactional Outbox in PostgreSQL (`OutboxMessage` in same UoW TX) | Direct RabbitMQ publish inside handler | Direct publish loses events on crash or fails staff writes when RabbitMQ is down (`NFR-CON-01`, `NFR-AV-01`) | Confirmed (`ADR-002`) |
| Multi-stop diversions (`DIS-D1`) | `DisruptionAffectedStop` child table (`StopIds[]`) | Single nullable `TargetStopId` column | `FR-NET-04` requires *"skipped stops marked"* (plural) and matches `DisruptionChangedEventV1.StopIds[]` | Proposed — pending team review |
| Delay precedence (`DIS-D2`) | Most specific scope (`Trip > Stop > Line > PeriodOnLine`), `max()` on ties | Sum all overlapping delays | Summing a line-wide delay and a trip-specific update of the same incident double-counts delay minutes | Proposed — pending team review |
| Notification filter thresholds (`Q-03`, `Q-04`) | Include `ChangeKind`, `DelayDeltaMinutes`, and affected horizon metadata in outbox payload | Hardcode 5-min / 7-day drop in core before confirmation | Keeps core schema stable while `DIS-T07` awaits team confirmation on `Q-03` and `Q-04` | Unresolved (`Q-03`, `Q-04`) |

## 4. Failure Handling, Security, and Consistency Considerations

- **Broker isolation (`NFR-AV-01`):** Write handlers commit strictly to PostgreSQL; RabbitMQ downtime never causes `5xx` on disruption registration or schedule updates.
- **Idempotent close guard:** Closing an already-closed disruption returns `409 Conflict` and emits zero duplicate `DisruptionChanged` events.
- **Timezone precision (`A-04`):** All `StartsAtUtc`/`EndsAtUtc` values are stored as UTC `timestamptz` and converted to `Europe/Lisbon` via `TimeZoneInfo` when comparing against `TimeOnly` trip stop times.
- **Authorization (`NFR-SEC-02`):** Write routes require `[Authorize("Staff")];` `GET /active` is `[AllowAnonymous]` (`D-04`).
