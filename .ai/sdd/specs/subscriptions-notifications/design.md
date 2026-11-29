# Feature Design — `subscriptions-notifications` (`metro-core` + `Metro.Notifications`)

- **Feature folder:** `.ai/sdd/specs/subscriptions-notifications/`
- **Traces to:** `FR-SUB-01..06`, `NFR-AV-01`, `NFR-AV-02`, `NFR-REL-02..03`, `NFR-CON-01`, `CON-ARC-02..05`, `ADR-001`, `ADR-002`

## 1. Architecture and Component Responsibilities

Implements the distributed boundary required by `CON-ARC-02` and `.ai/steering/conventions.md` (`src/Notifications/Metro.Notifications`):

- **Messaging Contracts (`src/Shared/Metro.Messaging.Contracts`):**
  - Immutable versioned event records (`DisruptionChangedEventV1`, `NetworkChangedEventV1`) carrying `MessageId`, `OccurredAt`, `CorrelationId` (`NFR-OBS-02`), `LineId`, `StopIds[]`, `TripTemplateIds[]`, `ChangeKind`, `Summary` (`CON-ARC-04`).
- **Outbox Publisher in `metro-core` (`Metro.Infrastructure.RabbitMQ`):**
  - `OutboxRelayBackgroundService`: polls unpublished `OutboxMessage` rows every `2 s`, publishes to RabbitMQ topic exchange `metro.events` with persistent delivery mode (`DeliveryMode = 2`), and marks `PublishedAt`. If RabbitMQ is unreachable, logs structured warning and retries on next tick without affecting `Metro.Api` HTTP threads (`NFR-AV-01`).
- **Independent Service (`src/Notifications/Metro.Notifications`):**
  - Separate ASP.NET Core / Worker host + own `Dockerfile` (`src/Notifications/Metro.Notifications/Dockerfile`) + own service `notifications` in `docker-compose.{yml,dev.yml,prod.yml}` + dedicated `rabbitmq:3-management-alpine` container.
  - **Consumer (`EventConsumerBackgroundService`):** durable RabbitMQ queue `notifications.events` bound to `metro.events` with dead-letter queue (`notifications.dlq`) for poison messages.
  - **Idempotency & Deduplication (`ADR-002`):**
    1. Transactionally checks & inserts `ProcessedMessage(MessageId)` (PK unique constraint) before creating notifications (`NFR-REL-02`, `FR-SUB-06`).
    2. Resolves matching `Subscription` rows via `DISTINCT UserId` so a passenger subscribed to both a line and a stop on that line receives at most 1 notification per `MessageId` (`FR-SUB-06`).
  - **Delivery:** Persists `InAppNotification` rows (`InAppEnabled && !IsMuted`) and sends email via `IEmailService` (`EmailEnabled && !IsMuted`).
  - **HTTP API (`/api/v1/subscriptions`, `/api/v1/notifications`):** JWT-authenticated (`SUB-D1`) endpoints restricted to caller's `UserId` (`FR-ACC-03`), plus `GET /health` checking PostgreSQL + RabbitMQ connectivity (`NFR-OBS-01`).

## 2. Distributed Outbox -> RabbitMQ -> Notifications Sequence

```mermaid
sequenceDiagram
    participant CORE as Metro.Api (Outbox DB)
    participant RELAY as OutboxRelayWorker
    participant RMQ as RabbitMQ (metro.events)
    participant NOTIF as Metro.Notifications
    participant DBN as Notifications DB (ProcessedMessages)

    Note over CORE: Core TX already committed Disruption + OutboxMessage
    RELAY->>CORE: Poll unpublished OutboxMessages
    RELAY->>RMQ: Publish DisruptionChangedEventV1 (MessageId, CorrelationId)
    RMQ-->>RELAY: Ack
    RELAY->>CORE: Mark PublishedAt = utcNow
    RMQ->>NOTIF: Deliver MessageId (at-least-once)
    NOTIF->>DBN: BEGIN TX -> Check/Insert ProcessedMessage(MessageId)
    alt MessageId already processed (FR-SUB-06)
        DBN-->>NOTIF: Duplicate PK
        NOTIF-->>RMQ: BasicAck (no duplicate notification)
    else First processing
        NOTIF->>DBN: Query DISTINCT unmuted subscribers matching Line/Stops/Trips
        NOTIF->>DBN: Insert InAppNotifications + COMMIT TX
        NOTIF->>NOTIF: Dispatch Email (for EmailEnabled subscribers)
        NOTIF-->>RMQ: BasicAck
    end
```

## 3. Fault Isolation and Degraded Mode (`NFR-AV-01`, `NFR-AV-02`)

- **When RabbitMQ or `Metro.Notifications` is down:** `Metro.Api` continues serving consultation, ticket acquisition, validation, and disruption registration normally (`NFR-AV-01`); `metro-web` isolates failures on the Subscriptions/Notifications panel with a graceful degraded-mode banner (`NFR-AV-02`).
- **When `Metro.Notifications` recovers:** `OutboxRelayBackgroundService` flushes backlog from PostgreSQL and RabbitMQ durable queues deliver all missed events (`NFR-REL-03`).
