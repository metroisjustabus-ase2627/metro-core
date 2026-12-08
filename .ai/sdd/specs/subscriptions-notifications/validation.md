# Validation — `subscriptions-notifications`

- **Feature folder:** `.ai/sdd/specs/subscriptions-notifications/`
- **Status:** Messaging contracts + JSON Schemas, RabbitMQ outbox relay, independent `Metro.Notifications` host/Dockerfile/migration, AMQP consumer + DLQ, REST APIs, and unit tests implemented and passing; multi-container system recovery test (`SUB-T06`) pending Docker/CI/DEI VMs.

## Scope and traceability

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `CON-ARC-01..04`, `FR-SUB-01..06`, `NFR-REL-02` (`SUB-S1..S2`, `SUB-S4..S5`) | `SUB-T01..05` | `src/Shared/Metro.Messaging.Contracts/`, `src/Infrastructure/Metro.Infrastructure.RabbitMQ/`, `src/Notifications/Metro.Notifications/` | `NotificationEventProcessorTests`, `OutboxRelayBackgroundServiceTests` | **Pass** (unit, 4/4) |
| `NFR-AV-01..02`, `NFR-REL-03`, `NFR-PERF-02` (`SUB-S3`, `SUB-S6`) | `SUB-T06` | `docker-compose.yml`, `OutboxRelayBackgroundService.cs`, `EventConsumerBackgroundService.cs` | `OutboxRelay_KeepsMessagesBufferedDuringBrokerOutage_AndPublishesAllTenAfterRecovery` (unit); live compose test pending | **Pass (unit) / Pending (live compose)** |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (.NET 10 SDK).

- Build & SCA: `dotnet build Metro.sln -c Release` (0 warnings, 0 errors); `dotnet list Metro.sln package --vulnerable --include-transitive` (0 vulnerable packages, including `RabbitMQ.Client 7.1.2`).
- Migration check: `dotnet-ef migrations has-pending-model-changes --no-build --context NotificationsDbContext` -> `No changes have been made to the model since the last migration.`
- Unit tests: `Metro.Notifications.Tests` (4/4 passed — deduplication, overlapping subscription fan-out, channel/mute & SMTP fault isolation, `Q-03` policy, and 10-event outbox outage/recovery simulation).

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity agent scaffolded `Metro.Messaging.Contracts`, `Metro.Infrastructure.RabbitMQ`, independent `Metro.Notifications` host/Dockerfile, EF Core `notifications` schema migration, and unit tests.
- Human review and significant decision(s): Removed password literals from design-time DbContext factories for Gitleaks compliance (`CON-DEP-05`); kept `Metro.Api` dependent only on PostgreSQL in `docker-compose.yml` to enforce `NFR-AV-01`.

## Limitations and reflection

- Live multi-container RabbitMQ + PostgreSQL + `Metro.Notifications` outage-and-recovery test (`SUB-T06`) requires Docker Compose / DEI VM execution (coordinated with CI/CD & VM deployment).
