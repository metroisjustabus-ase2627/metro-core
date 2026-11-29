# Specification Review — `subscriptions-notifications` (`metro-core`, PL6)

- **Feature folder:** `.ai/sdd/specs/subscriptions-notifications/`
- **Reviewed artifacts:** `requirements.md`, `design.md`, `tasks.md`, `docs/spec/requirements.md` v2, `ADR-001`, `ADR-002`

## 1. Review Findings and Human Decisions

| Finding | Identified by (AI/Human) | Decision (accept/reject/defer) | Justification |
| --- | :---: | :---: | --- |
| **F1 — Resolving `Q-02` (v1 §4.2 vs §4.3 conflict):** Milestone 1 listed subscriptions in `metro-core` (§4.2) while `metro-notifications` resolved recipients (§4.3), creating unclear database ownership. | Human + AI | **Accept (`Q-02` resolved)** | Assigned `Subscription`, `Notification`, and `ProcessedMessage` ownership exclusively to `Metro.Notifications` so `metro-core` stays decoupled (`CON-ARC-02`, `NFR-AV-01`). |
| **F2 — Overlapping subscriptions causing duplicate user alerts:** A passenger subscribed to both Line L and Stop S on Line L could receive two notifications for one disruption event unless deduplicated per `(MessageId, UserId)`. | AI | **Accept** | Enforced `DISTINCT UserId` subscriber resolution per `MessageId` plus `ProcessedMessages` deduplication (`FR-SUB-06`). |
| **F3 — Missing `CorrelationId` propagation across AMQP boundary:** `NFR-OBS-02` requires tracing one action across components via correlation ID. | AI | **Accept** | Included `CorrelationId` in `OutboxMessage` and `Metro.Messaging.Contracts` headers/payloads (`ADR-001`). |

## 2. Feature-Level Traceability Matrix

| Project source or documented assumption | Requirement ID | Design element | Task ID | Acceptance criterion |
| --- | --- | --- | --- | --- |
| `SRC-07`, `D-07`, `Q-02` | `FR-SUB-01..03`, `FR-SUB-05` | `Metro.Notifications` Subscription & Notification APIs | `SUB-T04`, `SUB-T05` | Passenger subscribes, toggles channels, reads/marks notifications read |
| `SRC-07`, `SRC-08` | `FR-SUB-04` | `EventConsumerBackgroundService` + subscriber matcher | `SUB-T05` | Only matching unmuted subscribers notified (`SUB-S1`) |
| `SRC-10`, `ADR-002` | `FR-SUB-06`, `NFR-REL-02` | `ProcessedMessages` PK + `DISTINCT UserId` | `SUB-T01`, `SUB-T05` | Re-delivered event or overlapping line/stop sub produces at most 1 notification (`SUB-S2`) |
| `SRC-10`, `SRC-12`, `ADR-001` | `NFR-AV-01`, `NFR-REL-03`, `NFR-CON-01` | `OutboxRelayBackgroundService` + RabbitMQ durable queue | `SUB-T03`, `SUB-T06` | Core API succeeds while broker/notifications are down; queued events deliver on recovery (`SUB-S3`) |
| `SRC-11` | `CON-ARC-02..04` | Separate `Metro.Notifications` host/Dockerfile + `Metro.Messaging.Contracts` | `SUB-T02`, `SUB-T04` | Independent container and versioned event schemas |

## 3. Testability Challenge (PL6 Part 5 Step 4)

Target requirement: **`NFR-AV-01` / `NFR-REL-03`** (fault isolation and zero-loss recovery) — 3 acceptance scenarios without inventing business rules:

1. **Consultation unaffected by broker outage:** With `rabbitmq` and `notifications` stopped, `GET /api/v1/lines` returns `200 OK` within normal latency.
2. **Core mutation queued safely during outage:** With `rabbitmq` stopped, `POST /api/v1/disruptions` returns `201 Created` and leaves an unpublished `OutboxMessage` in PostgreSQL.
3. **Zero-loss catch-up on recovery:** When `rabbitmq` and `notifications` are restarted, `OutboxRelayBackgroundService` publishes the queued message and affected subscribers receive their notification (`NFR-REL-03`).

## 4. Short AI-Use Record

- **Tool/model:** Antigravity agent following `.ai/prompts/01-sdd-feature-spec.md`.
- **Human review:** Confirmed `Q-02` resolution keeping `Metro.Notifications` strictly behind an independent container boundary (`CON-ARC-02`) and enforcing `ProcessedMessages` idempotency (`ADR-002`).
