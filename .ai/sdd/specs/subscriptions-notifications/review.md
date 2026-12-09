# Specification Review — `subscriptions-notifications` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/subscriptions-notifications/`
- **Reviewed artifacts:** `requirements.md`, `design.md`, `tasks.md`, `docs/spec/requirements.md` v2, `docs/architecture/architecture.mmd`, `ADR-001`, `ADR-002`

## 1. Review Findings and Human Decisions

| Finding | Identified by (AI/Human) | Decision (accept/reject/defer) | Justification |
| --- | :---: | :---: | --- |
| **F1 — Prematurely marking `Q-02` resolved (cross-artifact contradiction):** Previous `review.md` claimed `Accept (Q-02 resolved)` while `requirements.md`, `docs/spec/requirements.md` §8.3, `architecture.mmd`, and `tech-stack.md` still treated `Q-02` as Open/unconfirmed, and `tasks.md` had zero `Blocked` tasks. | AI (Gemini 2.5 Pro) | **Accept** — team sign-off 2026-12-03 (`Q-02` accepted) | Reverted `Q-02` honestly to `Open (proposed: Metro.Notifications owns subscriptions/notifications)`, updated `architecture.mmd` & `tech-stack.md` with explicit proposed `Q-02` notation, and marked `SUB-T04` & `SUB-T05` as `Blocked` explicitly. |
| **F2 — Overlapping subscriptions causing duplicate user alerts (`FR-SUB-06`):** A passenger subscribed to both Line L and Stop S on Line L could receive two notifications for one disruption event unless deduplicated per `(MessageId, OwnerUserId)`. | AI | **Accept** — team sign-off 2026-12-03 | Specified `DISTINCT OwnerUserId` subscriber resolution plus DB unique index `UX_Notification_Message_User (SourceMessageId, OwnerUserId)` alongside `ProcessedMessages(MessageId)`. |
| **F3 — Missing `CorrelationId` propagation across AMQP boundary (`NFR-OBS-02`):** End-to-end log tracing requires propagating correlation ID from HTTP through outbox and RabbitMQ. | AI | **Accept** — team sign-off 2026-12-03 | Included `CorrelationId` in `OutboxMessage`, `Metro.Messaging.Contracts`, and AMQP headers (`ADR-001`). |
| **F4 — ISO 29148 compound rows, omitted `NFR-AV-02`/`CON-ARC-01..05`, and missing scenarios:** Previous `requirements.md` merged `NFR-REL-02`/`NFR-REL-03` and `NFR-CON-01`/`NFR-PERF-02`, omitted `NFR-AV-02`, `FR-ACC-03`, and `CON-ARC-01..05` from §2/traceability matrix, and had no Gherkin scenarios for `FR-SUB-01`, `FR-SUB-02`, `FR-SUB-05`, `FR-ACC-03`, or `NFR-AV-02`. | AI (Gemini 2.5 Pro) | **Accept** — team sign-off 2026-12-03 | Split every requirement into a singular EARS row (`ISO 29148 C5`), added `SUB-S4`, `SUB-S5`, `SUB-S6`, and updated §2 Traceability Matrix to 100% coverage. |
| **F5 — `SUB-T03` marked Done, but Dev/Prod did not deploy the service (2026-12-08):** `rabbitmq` and `notifications` were only in the local `docker-compose.yml`; `docker-compose.dev.yml` / `docker-compose.prod.yml` had neither, and CI built no `metro-notifications` image. After the merge, CD-Dev run #7 was green with the API alone, so the deployed system was not distributed (`CON-ARC-01..03`). | Human (Filippo, checking the merge with Claude Opus 5.5) | **Accept, fixed** | Branch `feature/deploy-notifications`: CI second image, Dev/Prod compose services, `cd-dev.yml` health check on both components, `infra/deploy-notifications.sh` + offline test `tests/infra/notifications_deploy_test.sh` (6 cases). Lesson: a task status written by the agent was not checked against its completion condition (`docker compose config` of the Dev/Prod files). |
| **F6 — Notifications `/health` checks PostgreSQL only:** the `SUB-T04` completion condition asks for PostgreSQL + RabbitMQ checks. With RabbitMQ down the service still reports `Healthy`. | AI (Claude Opus 5.5) | **Accept, fixed (2026-12-09)** | Added `RabbitMqHealthCheck` (using existing `RabbitMQ.Client` with a bounded 3 s timeout, standby-safe when `RabbitMQ:Enabled=false` or `HostName` is blank) registered as `rabbitmq` alongside `postgresql` in `Metro.Notifications/Program.cs`, plus 3 unit tests (`RabbitMqHealthCheckTests`). When RabbitMQ is unreachable, `/health` now returns `503 Unhealthy`, gating releases in `deploy-notifications.sh`. |

## 2. Feature-Level Traceability Matrix

| Project source or documented assumption | Requirement ID | Design element | Task ID | Acceptance criterion |
| --- | --- | --- | --- | --- |
| `SRC-07`, `Q-02` | `FR-SUB-01`, `FR-SUB-02` | `Subscription` entity, `POST/GET/DELETE /api/v1/subscriptions` | `SUB-T01`, `SUB-T04`, `SUB-T05` | Passenger subscribes, lists, and removes subscription; removed subscription receives no further alerts (`SUB-S4`) |
| `SRC-07`, `D-07`, `Q-02` | `FR-SUB-03` | `Subscription` channel/mute flags (`EmailEnabled`, `InAppEnabled`, `IsMuted`) | `SUB-T01`, `SUB-T05` | With e-mail off, only in-app notification created; muted receives 0 (`SUB-S1`) |
| `SRC-07`, `SRC-08`, `Q-03`, `Q-04` | `FR-SUB-04` | `EventConsumerBackgroundService` + subscriber matcher | `SUB-T05` | Only matching unmuted subscribers notified across enabled channels (`SUB-S1`) |
| `SRC-07`, `D-07`, `Q-02` | `FR-SUB-05`, `FR-ACC-03` | `InAppNotification` inbox endpoints (`GET /api/v1/notifications`, mark-read, ownership check) | `SUB-T01`, `SUB-T04`, `SUB-T05` | Notifications listed newest-first and marked read; cross-passenger access returns `403` (`SUB-S5`) |
| `SRC-10`, `ADR-002` | `FR-SUB-06`, `NFR-REL-02` | `ProcessedMessage(MessageId)` PK + `DISTINCT OwnerUserId` + `UX_Notification_Message_User` | `SUB-T01`, `SUB-T05` | Re-delivered event or overlapping line/stop sub produces at most 1 notification (`SUB-S2`) |
| `SRC-10`, `ADR-001` | `NFR-AV-01` | Decoupled `OutboxRelay` + separate `Metro.Notifications` process | `SUB-T03`, `SUB-T06` | Core APIs return `200`/`201` while RabbitMQ and `Metro.Notifications` are stopped (`SUB-S3`) |
| `SRC-10` | `NFR-AV-02` | `metro-web` localized error handling for `502`/`503` on notifications proxy | `SUB-T06` | Only Subscriptions/Notifications UI degrades when `Metro.Notifications` is down (`SUB-S6`) |
| `SRC-10`, `SRC-12`, `ADR-002` | `NFR-REL-03`, `NFR-CON-01` | Transactional Outbox + RabbitMQ durable queue (`notifications.events`) | `SUB-T03`, `SUB-T06` | 10 events emitted during outage all process after restart with zero loss (`SUB-S3`) |
| `SRC-07`, `D-08` | `NFR-PERF-02` | `OutboxRelay` 2 s poll + async AMQP dispatch | `SUB-T06` | >= 95% notifications created within `60 s` when components are healthy (`SUB-S3`) |
| `SRC-11`, `SRC-12`, `ADR-001`, `ADR-002` | `CON-ARC-01..05` | Separate `Metro.Notifications` host/Dockerfile, RabbitMQ AMQP, `Metro.Messaging.Contracts`, `ADR-001`/`ADR-002` | `SUB-T02`, `SUB-T03`, `SUB-T04` | Independent container boundary, sync+async communication, versioned event schemas, justified ADRs |

## 3. Testability Challenge

Target requirement: **`NFR-AV-01` / `NFR-REL-03`** (fault isolation and zero-loss recovery) — 3 acceptance scenarios without inventing new business rules:

1. **Consultation unaffected by broker outage:** With `rabbitmq` and `notifications` stopped, `GET /api/v1/lines` returns `200 OK` within normal latency.
2. **Core mutation queued safely during outage:** With `rabbitmq` stopped, `POST /api/v1/disruptions` returns `201 Created` and commits an unpublished `OutboxMessage` in PostgreSQL.
3. **Zero-loss catch-up on recovery:** When `rabbitmq` and `notifications` restart, `OutboxRelayBackgroundService` publishes all queued rows and affected subscribers receive their notifications (`NFR-REL-03`).

## 4. Short AI-Use Record

- **Tool/model:** Antigravity (`Gemini 2.5 Pro`).
- **Representative instruction:** *"Audit `.ai/sdd/specs/subscriptions-notifications/` against SDD/TDD standards, ISO/IEC/IEEE 29148, and `architecture.mmd`; stop falsely claiming `Q-02` resolved, mark `SUB-T04`/`SUB-T05` blocked by `Q-02`, split compound NFR rows into singular statements, add `NFR-AV-02`/`CON-ARC-01..05` and scenarios `SUB-S4..S6`."*
- **Review findings & human decision status:** Reverted premature `Q-02 resolved` and `Reviewed` claims; `Q-02`, `Q-03`, `Q-04`, and `SUB-D1` await human team confirmation before `SUB-T04`/`SUB-T05` proceed. **Team sign-off 2026-12-03:** all decisions in `requirements.md` §4 accepted as proposed (`.ai/sdd/decision-log.md`).
