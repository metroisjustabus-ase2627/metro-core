# Validation — `subscriptions-notifications`

- **Feature folder:** `.ai/sdd/specs/subscriptions-notifications/`
- **Status:** Specification drafted & AI-reviewed (pending team sign-off and `Q-02` resolution); **implementation and executable tests not yet started (TDD baseline)**.

## Scope and traceability

Selected complete scenario(s) for implementation: `SUB-S1` through `SUB-S6` (minimum first target once `Q-02` is confirmed: `SUB-S2` and `SUB-S3` — idempotent deduplication and fault-isolation recovery).

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `FR-SUB-03`, `FR-SUB-04` (`SUB-S1`) | `SUB-T01`, `SUB-T05` (Blocked) | Not implemented yet (`Metro.Notifications`) | `SUB_S1_DisruptionEvent_NotifiesOnlyMatchingSubscribers` (planned) | **Blocked** (`Q-02`, `Q-03`, `Q-04`) |
| `FR-SUB-06`, `NFR-REL-02` (`SUB-S2`) | `SUB-T01`, `SUB-T05` (Blocked) | Not implemented yet (`ProcessedMessages`, `EventConsumer`) | `SUB_S2_DuplicateDeliveryAndOverlap_NotifiesOnce` (planned) | **Blocked** (`Q-02`) |
| `NFR-AV-01`, `NFR-REL-03`, `NFR-CON-01`, `NFR-PERF-02` (`SUB-S3`) | `SUB-T03`, `SUB-T06` | Not implemented yet (`OutboxRelay`, `tests/Metro.Integration.Tests/`) | `SUB_S3_BrokerAndNotificationsDown_CoreWorksAndRecovers` (planned) | **Not run** |
| `FR-SUB-01`, `FR-SUB-02` (`SUB-S4`) | `SUB-T01`, `SUB-T04` (Blocked), `SUB-T05` (Blocked) | Not implemented yet (`Metro.Notifications`) | `SUB_S4_CreateListDeleteSubscription_StopsNotifications` (planned) | **Blocked** (`Q-02`) |
| `FR-SUB-05`, `FR-ACC-03` (`SUB-S5`) | `SUB-T01`, `SUB-T04` (Blocked), `SUB-T05` (Blocked) | Not implemented yet (`Metro.Notifications`) | `SUB_S5_InboxOrderMarkReadAndOwnership403` (planned) | **Blocked** (`Q-02`) |
| `NFR-AV-02` (`SUB-S6`) | `SUB-T06` | Not implemented yet (`metro-web` + compose) | `SUB_S6_NotificationsDown_WebDegradesGracefully` (planned) | **Not run** |
| `CON-ARC-01..05` | `SUB-T02`, `SUB-T03`, `SUB-T04` (Blocked) | `docs/adr/ADR-001..002.md` done; `Metro.Messaging.Contracts` & `Metro.Notifications` pending | Contract tests + container inspection | **Blocked** (`Q-02`) |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (`Metro.sln`, .NET 10 SDK, Docker Compose with PostgreSQL 16 + RabbitMQ).

- Initial command: *Not run — `SUB-T04`/`SUB-T05` blocked on team confirmation of `Q-02` (`Metro.Notifications` ownership of subscriptions/notifications) and creation of `SUB-T01` failing tests.*
  Result: Neither `src/Shared/Metro.Messaging.Contracts` nor `src/Notifications/Metro.Notifications` exists yet; no tests executed.
- Final command(s): *Not run.*
  Result: Pending `Q-02` resolution and TDD implementation/execution.

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity (`Gemini 2.5 Pro`) aligned `validation.md` to the standard validation evidence structure and reverted premature `Q-02 resolved` claims.
- Human review and significant decision(s): Team must formally resolve `Q-02` (plus `Q-03`/`Q-04`) and confirm `metro-web` Nginx routing before `SUB-T04`/`SUB-T05` begin.
- Artifact refinements, if any: Split compound NFRs into singular ISO 29148 rows, added `NFR-AV-02`/`FR-ACC-03`/`CON-ARC-01..05` and scenarios `SUB-S4..S6`, synchronized `architecture.mmd` and `tech-stack.md`.

## Limitations and reflection

- Feature is at the pre-implementation validation-baseline stage; marking `SUB-T04` and `SUB-T05` as `Blocked` avoids writing cross-service APIs and database schemas before the team confirms `Q-02`.
