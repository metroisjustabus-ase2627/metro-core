# Feature Design — `subscriptions-notifications` (`metro-core` + `Metro.Notifications`)

- **Feature folder:** `.ai/sdd/specs/subscriptions-notifications/`
- **Traces to:** `FR-SUB-01..06`, `FR-ACC-03`, `NFR-AV-01`, `NFR-AV-02`, `NFR-REL-02..03`, `NFR-CON-01`, `NFR-PERF-02`, `CON-ARC-01..05`, `ADR-001`, `ADR-002`

## 1. Architecture, Domain Entities, and Component Responsibilities

Implements the distributed notification boundary required by `CON-ARC-01..05` and `.ai/steering/conventions.md` (`src/Notifications/Metro.Notifications`):

- **Messaging Contracts (`src/Shared/Metro.Messaging.Contracts`):**
  - Immutable versioned JSON contracts (`DisruptionChangedEventV1`, `NetworkChangedEventV1`) carrying `MessageId (Guid)`, `SchemaVersion ("1.0")`, `OccurredAtUtc`, `CorrelationId` (`NFR-OBS-02`), `LineId`, `StopIds[]`, `TripTemplateIds[]`, `ChangeKind`, `DelayDeltaMinutes?`, and `Summary` (`CON-ARC-04`).
- **Outbox Publisher in `metro-core` (`src/Infrastructure/Metro.Infrastructure.RabbitMQ`):**
  - `OutboxRelayBackgroundService`: polls unpublished `OutboxMessage` rows every `2 s` (`SELECT ... FOR UPDATE SKIP LOCKED`), publishes to RabbitMQ durable topic exchange `metro.events` (`DeliveryMode = 2`, headers including `CorrelationId`), and updates `PublishedAtUtc`. On broker failure, logs structured warning and retries with backoff without touching `Metro.Api` HTTP threads (`NFR-AV-01`).
- **Independent Service (`src/Notifications/Metro.Notifications`, pending `Q-02` confirmation):**
  - Separate ASP.NET Core Web + Worker host, own `Dockerfile` (`src/Notifications/Metro.Notifications/Dockerfile`), own `notifications` service in `docker-compose.{yml,dev.yml,prod.yml}`, and dedicated `rabbitmq:3-management-alpine` container (`CON-ARC-02`).
  - **Entities (own PostgreSQL schema `notifications`):**
    - `Subscription`: `Id`, `OwnerUserId`, `TargetType` (`Line`, `Stop`, `ScheduledTrip`), `TargetId`, `EmailEnabled`, `InAppEnabled`, `IsMuted`, `CreatedAtUtc`.
    - `InAppNotification`: `Id`, `OwnerUserId`, `SourceMessageId`, `Title`, `Body`, `CreatedAtUtc`, `ReadAtUtc?` — unique index `UX_Notification_Message_User (SourceMessageId, OwnerUserId)` providing DB-level defense-in-depth for `FR-SUB-06`.
    - `ProcessedMessage`: `MessageId (PK)`, `ProcessedAtUtc` (`NFR-REL-02`, `ADR-002`).
  - **AMQP Consumer (`EventConsumerBackgroundService`):** consumes durable queue `notifications.events` (bound to `metro.events`) with manual Ack/Nack and dead-letter queue `notifications.dlq` for malformed poison messages.
  - **HTTP API (`/api/v1/subscriptions`, `/api/v1/notifications`, `GET /health`):** stateless JWT Bearer authentication (`SUB-D1`), ownership guard returning `403 Forbidden` for cross-passenger access (`FR-ACC-03`), and `/health` checking PostgreSQL + RabbitMQ + `APP_VERSION` (`NFR-OBS-01`).

## 2. Interfaces, Cross-Boundary Interactions, and Sequence

| Boundary | Interaction Type | Protocol / Contract (`CON-ARC-04`) | Failure Case & Handling |
| --- | :---: | --- | --- |
| `metro-core` `OutboxRelay` -> `RabbitMQ` | Asynchronous | AMQP (`metro.events`, persistent `DeliveryMode=2`, JSON schema v1) | Broker unreachable -> row stays unpublished in PostgreSQL and retries on next poll (`NFR-AV-01`, `NFR-REL-03`). |
| `RabbitMQ` -> `Metro.Notifications` | Asynchronous (at-least-once) | AMQP durable queue `notifications.events` + `notifications.dlq` | Duplicate delivery -> `ProcessedMessages` PK catches repeat (`FR-SUB-06`); unparseable poison message -> routed to `notifications.dlq`; consumer down -> messages buffer durably in RabbitMQ (`NFR-REL-03`). |
| `metro-web` (Nginx proxy) -> `Metro.Notifications` (proposed `Q-02`) | Synchronous | HTTP/JSON (`OpenAPI v1`, JWT Bearer) | `Metro.Notifications` down -> `502`/`503` caught solely by Notifications/Subscriptions UI panel showing degraded-mode banner (`NFR-AV-02`); `metro-core` endpoints unaffected. |
| `Metro.Notifications` -> SMTP (`IEmailService`) | Synchronous external I/O | SMTP with bounded `<= 5 s` timeout (`NFR-REL-01`) | E-mail failure logs structured error with `CorrelationId` and does not roll back already-persisted `InAppNotification`. |

```mermaid
sequenceDiagram
    participant CORE as Metro.Api (Outbox DB)
    participant RELAY as OutboxRelayWorker
    participant RMQ as RabbitMQ (metro.events)
    participant NOTIF as Metro.Notifications
    participant DBN as Notifications Schema (ProcessedMessages)

    Note over CORE: Core TX already committed Disruption + OutboxMessage
    RELAY->>CORE: Poll unpublished OutboxMessages (SKIP LOCKED)
    RELAY->>RMQ: Publish DisruptionChangedEventV1 (MessageId, CorrelationId)
    RMQ-->>RELAY: Publisher Confirm / Ack
    RELAY->>CORE: Mark PublishedAtUtc = utcNow
    RMQ->>NOTIF: Deliver MessageId (at-least-once)
    NOTIF->>DBN: BEGIN TX -> Insert ProcessedMessage(MessageId)
    alt MessageId already processed (FR-SUB-06)
        DBN-->>NOTIF: Unique PK violation (23505)
        NOTIF-->>RMQ: BasicAck (no duplicate notification)
    else First processing
        NOTIF->>DBN: Query DISTINCT OwnerUserId for matching unmuted subscriptions
        NOTIF->>DBN: Insert InAppNotifications (UX MessageId+OwnerUserId) + COMMIT TX
        NOTIF->>NOTIF: Dispatch Email (for EmailEnabled subscribers)
        NOTIF-->>RMQ: BasicAck
    end
```

## 3. Design Decisions, Alternatives Considered, Assumptions, and Unresolved Questions

| Decision Area | Chosen Design | Alternative Considered | Rationale | Status |
| --- | --- | --- | --- | --- |
| Subscription ownership (`Q-02`) | `Metro.Notifications` owns subscriptions/notifications in own schema + exposes HTTP endpoints | Keep subscriptions in `metro-core` and query core over HTTP/DB from `Metro.Notifications` | Avoids shared-DB coupling and synchronous callback failures during core/notification outages (`CON-ARC-02`, `NFR-AV-01`) | Unresolved (`Q-02`, blocks `SUB-T04`, `SUB-T05`) |
| Async transport (`ADR-001`) | `RabbitMQ` durable topic exchange + Transactional Outbox | Synchronous HTTP webhook `core -> notifications` | Eliminates temporal coupling and prevents notification outages from blocking core writes (`NFR-AV-01`) | Confirmed (`ADR-001`, `ADR-002`) |
| Authentication in `Metro.Notifications` (`SUB-D1`) | Stateless shared JWT validation (`Authentication:JWT`) | Token introspection HTTP call to `metro-core` | Prevents cascading runtime dependency between services | Proposed — pending team review |
| Notification suppression (`Q-03`, `Q-04`) | Configurable policy inside `EventConsumerBackgroundService` | Hardcode 5-min / 7-day rule before team sign-off | Avoids silently deciding open questions before team sign-off | Unresolved (`Q-03`, `Q-04`) |

## 4. Failure Handling, Security, and Consistency Considerations

- **Fault isolation (`NFR-AV-01`, `NFR-AV-02`):** Stopping `rabbitmq` and `notifications` leaves `Metro.Api` 100% operational; `metro-web` isolates failures to the Subscriptions/Notifications panel.
- **Double-layered deduplication (`FR-SUB-06`, `NFR-REL-02`):** Both `ProcessedMessage(MessageId)` (message redelivery) and `DISTINCT OwnerUserId` + `UX_Notification_Message_User` (overlapping line+stop+trip subscriptions) enforce at-most-once delivery per passenger per event.
- **Observability (`NFR-OBS-02`):** `CorrelationId` flows from HTTP request -> `OutboxMessage` -> AMQP header -> `Metro.Notifications` structured logs.
