# Feature Specification — `subscriptions-notifications` (`metro-core` + `Metro.Notifications`)

- **Feature folder:** `.ai/sdd/specs/subscriptions-notifications/`
- **Parent system spec:** `docs/spec/requirements.md` v2 (`FR-SUB-01..06`, `FR-ACC-03`, `NFR-AV-01`, `NFR-AV-02`, `NFR-REL-02`, `NFR-REL-03`, `NFR-CON-01`, `NFR-PERF-02`, `CON-ARC-01..05`; decision `D-07`, open questions `Q-02`, `Q-03`, `Q-04`)
- **Related ADRs:** `docs/adr/ADR-001-distributed-architecture-and-communication.md`, `docs/adr/ADR-002-transactional-outbox-and-idempotency.md`
- **Status:** Approved 2026-12-03 — team sign-off: proposals by Pepe and Daniel accepted by Filippo (majority of the team); see `.ai/sdd/decision-log.md`

## 1. Feature Description, User Stories, and Context

Implements passenger subscriptions to lines, stops, and scheduled trips (`FR-SUB-01..03`), in-app notification inbox reading (`FR-SUB-05`), and the **independently deployable notification component** (`Metro.Notifications`) communicating asynchronously via `RabbitMQ` (`CON-ARC-01..05`, `ADR-001`) with strict fault isolation (`NFR-AV-01`, `NFR-AV-02`), zero event loss (`NFR-REL-03`, `NFR-CON-01`), and at-most-once passenger delivery (`FR-SUB-06`, `NFR-REL-02`).

### User Stories
- **US-SUB-01:** As a **Passenger**, I want to subscribe to lines, stops, or scheduled trips, choose channels (e-mail, in-app), mute or remove subscriptions, so that I only receive alerts I care about.
- **US-SUB-02:** As a **Passenger**, I want to read my in-app notifications newest-first and mark them as read without seeing other passengers' notifications, so that I stay informed about disruptions and schedule changes.
- **US-SUB-03:** As a **System Architect / Operator**, I want `Metro.Notifications` deployed in its own container consuming RabbitMQ events idempotently, so that broker/notification outages never block core bus operations and missed events recover automatically.

### Supporting Project Statement Passages (`v1.1`, 2026-11-17)
- **Technical Description §7 (accounts, subscriptions) [`SRC-07`]:** *"determine which passengers are affected and notify them"*; *"control their subscriptions and notification preferences"*.
- **Technical Description §8 (operational staff) [`SRC-08`]:** changes *"may result in notifications"*.
- **Technical Description §10 (failures) [`SRC-10`]:** failures should not make *"the entire system unavailable"*; no *"same ticket… same validation… same notification multiple times"*.
- **Application and Architecture [`SRC-11`]:** *"distributed, multi-component; minimum set of components; A single backend… does not satisfy"*.
- **Communication and Integration [`SRC-12`]:** *"synchronous and asynchronous communication, failures, retries, duplicates, consistency"*.

### Actors, Inputs, Outputs, and External Dependencies
- **Actors:** `Passenger` (manages own subscriptions/preferences and reads own notifications), `metro-core` `OutboxRelay` (asynchronous event producer), `Metro.Notifications` (asynchronous consumer and delivery boundary), `metro-web` (synchronous client with graceful degraded mode).
- **Inputs:** Subscription payloads (`TargetType`, `TargetId`, `EmailEnabled`, `InAppEnabled`, `IsMuted`), mark-read commands, AMQP events (`DisruptionChangedEventV1`, `NetworkChangedEventV1` with `MessageId`, `CorrelationId`, `LineId`, `StopIds[]`, `TripTemplateIds[]`).
- **Outputs:** Subscription & InAppNotification DTOs (`200`, `201`, `204`), e-mail messages (`IEmailService`), `GET /health` report, errors (`400`, `401`, `403`, `404`).
- **External components / interfaces:** `RabbitMQ` (`rabbitmq:3-management-alpine`, durable topic exchange `metro.events`, queue `notifications.events`, DLQ `notifications.dlq`), `PostgreSQL 16` (core outbox + notifications schema/DB pending `Q-02`), SMTP server, `metro-web` Nginx proxy.

### Scope and Boundaries
- **In scope:** Subscription CRUD & per-subscription channel/mute preferences (`FR-SUB-01..03`), `Metro.Messaging.Contracts` versioned schemas (`CON-ARC-04`), RabbitMQ container + Outbox relay (`NFR-CON-01`, `NFR-REL-03`), independent `Metro.Notifications` host/container (`CON-ARC-01..03`, `CON-ARC-05`), idempotent consumer & deduplication (`FR-SUB-04`, `FR-SUB-06`, `NFR-REL-02`), in-app inbox (`FR-SUB-05`, `FR-ACC-03`), e-mail dispatch (`D-07`), and fault-isolation / degraded-mode behavior (`NFR-AV-01`, `NFR-AV-02`, `NFR-PERF-02`).
- **Out of scope:** Native mobile apps, SMS, mobile push notifications (`docs/spec/requirements.md` §7), disruption/schedule creation (`disruptions`, `network-maintenance`).

## 2. Requirements (EARS + Origin, ISO/IEC/IEEE 29148)

| ID | Statement (EARS) | Source | Origin | Pri |
| --- | --- | --- | :---: | :---: |
| `FR-SUB-01` | While authenticated as `Passenger`, the system shall let the passenger subscribe to a `Line`, `Stop`, or `ScheduledTrip`, storing `TargetType`, `TargetId`, `EmailEnabled`, `InAppEnabled`, and `IsMuted`. | SRC-07 | S | Must |
| `FR-SUB-02` | While authenticated as `Passenger`, the system shall let the passenger list and delete their own subscriptions; after deletion, future events for that target shall not notify that passenger. | SRC-07 | S | Must |
| `FR-SUB-03` | While authenticated as `Passenger`, the system shall let the passenger update `EmailEnabled`, `InAppEnabled`, and `IsMuted` per subscription (`D-07`). | SRC-07 | S + T (D-07) | Must |
| `FR-SUB-04` | When a `DisruptionChangedEventV1` or `NetworkChangedEventV1` arrives from `metro-core`, `Metro.Notifications` shall resolve all unmuted subscribers matching the affected line, stops, or trips and notify each affected passenger across their enabled channels. | SRC-07, SRC-08 | S | Must |
| `FR-SUB-05` | While authenticated as `Passenger`, the system shall let the passenger list their in-app notifications ordered newest-first and mark individual notifications as read (`ReadAtUtc`). | SRC-07 | T (D-07) | Should |
| `FR-SUB-06` | If the same `MessageId` is delivered to `Metro.Notifications` more than once, or if one passenger holds overlapping subscriptions matching the same event (e.g., both Line L and Stop S on L), then the system shall notify that passenger at most once for that event. | SRC-10 | S | Must |
| `FR-ACC-03` | While authenticated as `Passenger`, if the caller attempts to view, update, or delete another passenger's subscription or notification, then the system shall refuse the request with `403 Forbidden`. | SRC-07 | D | Must |
| `NFR-AV-01` | While `Metro.Notifications` or `RabbitMQ` is unavailable, `metro-core` consultation, ticket acquisition, validation, and disruption registration shall continue returning normal responses. | SRC-10 | S | Must |
| `NFR-AV-02` | If `Metro.Notifications` is unavailable, then `metro-web` shall isolate the error banner strictly to the Subscriptions/Notifications UI while keeping consultation, tickets, and validator flows operational. | SRC-10 | D | Should |
| `NFR-REL-02` | Messages between `metro-core` and `Metro.Notifications` shall be delivered at-least-once via durable RabbitMQ queues and processed idempotently using a unique `MessageId` recorded in `ProcessedMessages`. | SRC-10, SRC-12 | S | Must |
| `NFR-REL-03` | If `Metro.Notifications` is down when core events are emitted, then upon restart it shall process 100% of pending events (e.g., 10 emitted events produce 10 processed events after recovery). | SRC-10 | D | Must |
| `NFR-CON-01` | When a core mutation must notify subscribers, the core state change and its `OutboxMessage` shall commit in the same PostgreSQL transaction (`ADR-002`), and `Metro.Notifications` shall converge eventually. | SRC-12 | S | Must |
| `NFR-PERF-02` | While all components are healthy, at least 95% of passenger notifications shall be created within `60 s` of the triggering core commit (`D-08`). | SRC-07 | T (D-08) | Should |
| `CON-ARC-01` | The system shall remain distributed across multiple deployable components; subscriptions/notifications shall not be collapsed into a single monolithic REST backend with `metro-core`. | SRC-11 | S | Must |
| `CON-ARC-02` | `Metro.Notifications` shall run behind an independent application boundary with its own process, `Dockerfile`, container image, and `/health` endpoint. | SRC-11 | S | Must |
| `CON-ARC-03` | `metro-core` and `Metro.Notifications` shall communicate asynchronously via AMQP (`RabbitMQ`), while `metro-web` communicates synchronously over HTTP/JSON. | SRC-12 | S | Must |
| `CON-ARC-04` | All HTTP endpoints (`OpenAPI v1`) and AMQP events (`DisruptionChangedEventV1`, `NetworkChangedEventV1` JSON schemas) shall be explicitly defined and versioned in `Metro.Messaging.Contracts`. | SRC-11, SRC-12 | S | Must |
| `CON-ARC-05` | Communication protocols, data formats, and outbox consistency choices shall be documented and justified in `ADR-001` and `ADR-002`. | SRC-12 | S | Must |

## 3. Acceptance Scenarios (Given / When / Then)

```gherkin
Scenario: SUB-S1 — Disruption notifies only matching unmuted subscribers through enabled channels (FR-SUB-03, FR-SUB-04)
  Given Passenger A subscribed to Line L1 (InAppEnabled=true, EmailEnabled=false, IsMuted=false)
  And Passenger B subscribed to Line L2 (InAppEnabled=true, EmailEnabled=true, IsMuted=false)
  And Passenger C subscribed to Line L1 with IsMuted=true
  When Staff registers a cancellation on a trip of Line L1
  Then Passenger A receives 1 in-app notification and 0 e-mails
  And Passengers B and C receive 0 notifications

Scenario: SUB-S2 — Duplicate delivery and overlapping subscriptions produce at most one notification (FR-SUB-06, NFR-REL-02)
  Given Passenger A subscribed to both Line L1 and Stop S1 (belonging to L1)
  When DisruptionChangedEventV1 with MessageId M1 (affecting L1 and S1) is delivered twice to RabbitMQ
  Then Passenger A receives exactly 1 notification for M1
  And ProcessedMessages contains 1 row for M1

Scenario: SUB-S3 — Fault isolation and zero-loss recovery after outage (NFR-AV-01, NFR-REL-03, NFR-CON-01, NFR-PERF-02)
  Given RabbitMQ and Metro.Notifications containers are stopped
  When visitors call GET /api/v1/lines and Staff registers 10 disruptions
  Then all HTTP requests succeed (200/201) and 10 OutboxMessage rows remain queued in PostgreSQL
  When RabbitMQ and Metro.Notifications restart
  Then all 10 queued events are relayed and processed within 60 s once healthy

Scenario: SUB-S4 — Passenger creates, lists, and deletes a subscription (FR-SUB-01, FR-SUB-02)
  Given an authenticated Passenger P1
  When P1 creates a subscription to Line L1 and lists GET /api/v1/subscriptions
  Then Line L1 appears in P1's subscription list
  When P1 deletes that subscription and Staff later registers a disruption on L1
  Then P1 receives 0 notifications for that disruption

Scenario: SUB-S5 — In-app notifications ordered newest-first, mark-read, and ownership isolation (FR-SUB-05, FR-ACC-03)
  Given Passenger P1 has 2 notifications (N1 at 08:00, N2 at 09:00) and Passenger P2 is authenticated
  When P1 calls GET /api/v1/notifications
  Then N2 appears before N1
  When P1 marks N2 as read
  Then N2 shows ReadAtUtc != null
  When P2 requests or tries to mark N2 as read or delete P1's subscription
  Then the response is 403 Forbidden

Scenario: SUB-S6 — Degraded frontend mode when Metro.Notifications is stopped (NFR-AV-02)
  Given Metro.Notifications container is stopped while metro-core and metro-web are running
  When a Passenger opens metro-web
  Then the Subscriptions/Notifications panel displays a localized service-unavailable notice
  And public consultation and ticket wallet continue functioning normally
```

## 4. Assumptions, Team Decisions, and Open Questions

| ID | Type | Statement | Reason | Status |
| --- | --- | --- | --- | --- |
| `Q-02` | Open Question (`v2 §8.3`) | Which component owns subscriptions and notification endpoints? **Proposed:** `Metro.Notifications` owns `Subscription`, `Notification`, and `ProcessedMessage` in its own PostgreSQL schema/DB and exposes `/api/v1/subscriptions` and `/api/v1/notifications` (proxied via `metro-web` Nginx); `metro-core` never queries subscriptions and publishes self-contained events with `LineId`, `StopIds[]`, `TripTemplateIds[]`. | Directly addresses v1 §4.2 vs §4.3 ambiguity and enforces `CON-ARC-02` & `NFR-AV-01`/`NFR-AV-02`. Must be confirmed by team + `metro-web` routing before coding `SUB-T04`/`SUB-T05`. | Accepted 2026-12-03: `Metro.Notifications` owns subscriptions and notifications |
| `SUB-D1` | Decision | `Metro.Notifications` validates the same `metro-core` JWT signing key, issuer, and audience (`Authentication:JWT`), authorizing `Passenger`/`Staff` statelessly without calling `metro-core` at runtime. | Keeps process boundaries decoupled (`NFR-AV-01`) without duplicating user/password tables. | Accepted 2026-12-03 (as proposed) |
| `Q-03` / `Q-04` | Open Questions (`v2 §8.3`) | Minor delay delta threshold (`>= 5` min) and schedule-change horizon (`7` days) governing whether `EventConsumerBackgroundService` suppresses low-impact update notifications. | Linked from `disruptions`; tracked openly so filtering logic is not silently hardcoded. | Accepted 2026-12-03: notify on creation, delay change >= 5 min, and closing (Q-03); schedule changes notify trips in the next 7 days (Q-04) |
