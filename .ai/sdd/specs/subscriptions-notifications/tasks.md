# Implementation and Validation Tasks — `subscriptions-notifications` (`metro-core` + `Metro.Notifications`)

- **Feature folder:** `.ai/sdd/specs/subscriptions-notifications/`
- **Traces to:** `FR-SUB-01..06`, `NFR-AV-01`, `NFR-AV-02`, `NFR-REL-02..03`, `NFR-CON-01`, `CON-ARC-02..04`

| Task ID | Description | Requirement(s) | Area / Files | Depends On | Verifiable Completion Condition | Status |
| --- | --- | --- | --- | --- | --- | :---: |
| `SUB-T01` | Write failing tests for deduplication (`SUB-S2`), channel filtering (`SUB-S1`), and outbox atomicity (`NFR-CON-01`) (PL7 Red) | `FR-SUB-03..06`, `NFR-REL-02` | `tests/Metro.Notifications.Tests/` | — | Initial test execution fails against missing `Metro.Notifications`; recorded in `validation.md` | Pending |
| `SUB-T02` | Create `Metro.Messaging.Contracts` project with JSON schema-versioned events (`DisruptionChangedEventV1`, `NetworkChangedEventV1`) | `CON-ARC-04` | `src/Shared/Metro.Messaging.Contracts/` | — | Contracts serialize/deserialize cleanly with `MessageId` & `CorrelationId` | Pending |
| `SUB-T03` | Implement `OutboxRelayBackgroundService` in `Metro.Infrastructure.RabbitMQ` and add `rabbitmq` + `notifications` services to `docker-compose*.yml` | `NFR-CON-01`, `NFR-REL-03`, `CON-DEP-01` | `src/Infrastructure/Metro.Infrastructure.RabbitMQ/`, `docker-compose*.yml` | `SUB-T02`, `disruptions` | `docker compose config -q` valid; relay handles broker down gracefully | Pending |
| `SUB-T04` | Scaffold `src/Notifications/Metro.Notifications` (separate host + `Dockerfile` + `/health`) with Subscription, Notification, and `ProcessedMessage` persistence | `CON-ARC-02`, `NFR-OBS-01`, `FR-SUB-01..05` | `src/Notifications/Metro.Notifications/` | `SUB-T01`, `SUB-T02` | Separate container builds and reports `/health` status | Pending |
| `SUB-T05` | Implement idempotent AMQP consumer (`ProcessedMessages` + `DISTINCT UserId`), email/in-app dispatch, and subscription/notification REST APIs | `FR-SUB-01..06`, `NFR-REL-02` | `src/Notifications/Metro.Notifications/` | `SUB-T04` | Unit & integration tests pass `SUB-S1`, `SUB-S2` | Pending |
| `SUB-T06` | Execute fault-isolation & recovery system test: stop RabbitMQ & `notifications`, run core API flows, restart containers, verify all queued events deliver (`SUB-S3`) | `NFR-AV-01`, `NFR-REL-03`, `NFR-PERF-02` | `tests/Metro.Integration.Tests/` | `SUB-T03`, `SUB-T05` | System test passes all assertions in CI/Dev environment | Pending |
