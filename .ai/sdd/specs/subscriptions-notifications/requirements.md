# Feature Specification — `subscriptions-notifications` (`metro-core` + `Metro.Notifications`)

- **Feature folder:** `.ai/sdd/specs/subscriptions-notifications/`
- **Parent system spec:** `docs/spec/requirements.md` v2 (`FR-SUB-01..06`, `NFR-AV-01`, `NFR-AV-02`, `NFR-REL-02`, `NFR-REL-03`, `NFR-CON-01`, `NFR-PERF-02`, `CON-ARC-02..05`; decision `D-07`, open question `Q-02`)
- **Related ADRs:** `docs/adr/ADR-001-distributed-architecture-and-communication.md`, `docs/adr/ADR-002-transactional-outbox-and-idempotency.md`
- **Status:** Reviewed (PL6)

## 1. Scope and Boundaries

Implements passenger subscriptions to lines, stops, and trips (`FR-SUB-01..03`), in-app notification reading (`FR-SUB-05`), and the **independently deployable notification service** (`Metro.Notifications`) communicating asynchronously via RabbitMQ (`CON-ARC-02`, `CON-ARC-03`, `ADR-001`) with strict fault isolation (`NFR-AV-01`) and at-most-once user notification delivery (`FR-SUB-06`, `NFR-REL-02`).

- **In scope:** Subscription & channel preference management (`FR-SUB-01..03`), `Metro.Messaging.Contracts` versioned event schemas (`CON-ARC-04`), RabbitMQ broker container + Transactional Outbox relay in `metro-core` (`NFR-CON-01`), independent `Metro.Notifications` host/container consuming events idempotently (`FR-SUB-04`, `FR-SUB-06`, `NFR-REL-02`, `NFR-REL-03`), in-app notifications inbox (`FR-SUB-05`), and e-mail dispatch (`D-07`).
- **Out of scope:** Native mobile push / SMS (`docs/spec/requirements.md` §7), network/disruption creation (`network-maintenance`, `disruptions`).

## 2. Requirements (EARS + Origin)

| ID | Statement (EARS) | Source | Origin | Pri |
| --- | --- | --- | :---: | :---: |
| `FR-SUB-01` | While authenticated as `Passenger`, the system shall let the passenger subscribe to a line, a stop, or a scheduled trip, storing `TargetType`, `TargetId`, `EmailEnabled`, `InAppEnabled`, and `IsMuted`. | SRC-07 | S | Must |
| `FR-SUB-02` | While authenticated as `Passenger`, the system shall let the passenger list and delete their own subscriptions (`FR-ACC-03`); after deletion, future events for that target shall not notify them. | SRC-07 | S | Must |
| `FR-SUB-03` | While authenticated as `Passenger`, the system shall let the passenger toggle `EmailEnabled`, `InAppEnabled`, and `IsMuted` (off) per subscription (`D-07`). | SRC-07 | S + T (D-07) | Must |
| `FR-SUB-04` | When a `DisruptionChanged` or `NetworkChanged` event arrives from `metro-core`, `Metro.Notifications` shall resolve all unmuted subscribers matching the affected line, stops, or trips and notify each passenger once across their enabled channels. | SRC-07, SRC-08 | S | Must |
| `FR-SUB-05` | While authenticated as `Passenger`, the system shall let the passenger list their in-app notifications newest-first and mark individual notifications as read (`FR-ACC-03`). | SRC-07 | T (D-07) | Should |
| `FR-SUB-06` | If the same event `MessageId` is delivered to `Metro.Notifications` more than once, or a passenger matches multiple scopes of the same change (e.g., both Line L and Stop S), then the system shall notify that passenger at most once for that event. | SRC-10 | S | Must |
| `NFR-AV-01` | While `Metro.Notifications` or `RabbitMQ` is stopped/unavailable, `metro-core` consultation, acquisition, validation, and disruption registration shall keep returning normal responses. | SRC-10 | S | Must |
| `NFR-REL-02` / `NFR-REL-03` | Events shall be delivered at-least-once via RabbitMQ, processed idempotently via `ProcessedMessages(MessageId)`, and every event emitted while `Metro.Notifications` was down shall be processed upon restart. | SRC-10, SRC-12 | S + D | Must |
| `NFR-CON-01` | Core state changes and `OutboxMessage` records shall commit in the same PostgreSQL transaction (`ADR-002`) with eventual convergence within `60 s` (`NFR-PERF-02`). | SRC-12 | S | Must |

## 3. Acceptance Scenarios (Given / When / Then)

```gherkin
Scenario: SUB-S1 — Disruption notifies only matching subscribers through enabled channels (FR-SUB-03, FR-SUB-04)
  Given Passenger A subscribed to Line L1 (InApp=true, Email=false) and Passenger B subscribed to Line L2
  When Staff registers a cancellation on a trip of Line L1
  Then A receives 1 in-app notification and 0 e-mails
  And B receives 0 notifications

Scenario: SUB-S2 — Duplicate delivery and overlapping subscriptions produce at most one notification (FR-SUB-06, NFR-REL-02)
  Given Passenger A subscribed to both Line L1 and Stop S1 (which belongs to L1)
  When DisruptionChanged event E1 (affecting L1 and S1) is published twice to RabbitMQ
  Then Passenger A receives exactly 1 notification for E1

Scenario: SUB-S3 — Fault isolation and recovery after outage (NFR-AV-01, NFR-REL-03)
  Given RabbitMQ and Metro.Notifications containers are stopped
  When visitors query GET /api/v1/lines and Staff registers 3 disruptions
  Then all HTTP requests succeed (200/201) and 3 OutboxMessage rows remain queued in PostgreSQL
  When RabbitMQ and Metro.Notifications restart
  Then all 3 queued events are relayed and delivered to affected subscribers
```

## 4. Assumptions, Decisions and Open Questions

| ID | Type | Statement | Reason | Status |
| --- | --- | --- | --- | --- |
| `Q-02` | Decision (resolves `v2 Q-02`) | **Proposed boundary resolution:** `Metro.Notifications` owns the `Subscription` and `Notification` tables (separate schema/DB boundary) and exposes subscription/notification HTTP endpoints (or API gateway proxy via `metro-web`); `metro-core` never queries subscriptions and publishes self-contained events carrying `LineId`, affected `StopIds`, and `TripTemplateIds`. | Directly answers `docs/spec/requirements.md` §8.3 `Q-02` and enforces `CON-ARC-02` ("notifications behind an independent application boundary") so a `Metro.Notifications` outage cannot affect `metro-core` (`NFR-AV-01`, `NFR-AV-02`). | Proposed — confirm with `metro-web` routing |
| `SUB-D1` | Decision | `Metro.Notifications` validates the same `metro-core` JWT signing key/issuer/audience (`Authentication:JWT`), enabling seamless `Passenger` authentication without a second login. | Avoids duplicating user/password tables while keeping process and deployment boundaries independent (`CON-ARC-02`). | Proposed |
