# Validation — `subscriptions-notifications`

- **Feature folder:** `.ai/sdd/specs/subscriptions-notifications/`
- **Status:** Messaging contracts + JSON Schemas, RabbitMQ outbox relay, independent `Metro.Notifications` host/Dockerfile/migration, AMQP consumer + DLQ, REST APIs, unit tests, PostgreSQL HTTP integration tests + `NFR-REL-01` timeout tests (`CI Run #55`), JSON Schema Outbox contract tests, and live Dev VM E2E system test passing (`system-test-dev-2026-12-08.md`).

## Scope and traceability

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `CON-ARC-01..04`, `FR-SUB-01..06`, `NFR-REL-02` (`SUB-S1..S2`, `SUB-S4..S5`) | `SUB-T01..05` | `src/Shared/Metro.Messaging.Contracts/`, `src/Infrastructure/Metro.Infrastructure.RabbitMQ/`, `src/Notifications/Metro.Notifications/` | `NotificationEventProcessorTests` (`4/4`), `NotificationsApiIntegrationTests` (HTTP+Postgres CRUD, 409, 403 ownership, Swagger, `/health`), `OutboxRelayBackgroundServiceTests`, `InterfaceContractTests`, `tests/system/e2e_disruption_notification.sh` | **Pass** (CI Run #55 + Dev VM E2E) |
| `NFR-AV-01..02`, `NFR-REL-03`, `NFR-PERF-02` (`SUB-S3`, `SUB-S6`) | `SUB-T06` | `docker-compose.yml`, `OutboxRelayBackgroundService.cs`, `EventConsumerBackgroundService.cs` | `OutboxRelay_KeepsMessagesBufferedDuringBrokerOutage_AndPublishesAllTenAfterRecovery`, `tests/system/e2e_disruption_notification.sh --fault` (`15/15`) | **Pass** (unit + Dev VM E2E) |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (.NET 10 SDK).

- Build & SCA: `dotnet build Metro.sln -c Release` (0 warnings, 0 errors); `dotnet list Metro.sln package --vulnerable --include-transitive` (0 vulnerable packages, including `RabbitMQ.Client 7.1.2`).
- Migration check: `dotnet-ef migrations has-pending-model-changes --no-build --context NotificationsDbContext` -> `No changes have been made to the model since the last migration.`
- Unit tests: `Metro.Notifications.Tests` (4/4 passed — deduplication, overlapping subscription fan-out, channel/mute & SMTP fault isolation, `Q-03` policy, and 10-event outbox outage/recovery simulation).

- 2026-12-08 (`SUB-T03` deployment part, Filippo + Claude Opus 5.5, tests first):
  - **Red:** `bash tests/infra/notifications_deploy_test.sh` before `infra/deploy-notifications.sh` existed → `Result: 6 passed, 13 failed` (the 6 passing checks only assert a non-zero exit or no docker call).
  - **Green:** same command after the script → `Result: 19 passed, 0 failed` (N1 first release starts RabbitMQ before notifications and never recreates PostgreSQL; N2 new release; N3 broken release → previous version restored, exit non-zero; N4 broken first release → service stopped; N5 Blue-Green tags in `slots.env` kept; N6 non-SHA tag refused). Mutation check: without the rollback line the suite reports `2 failed`. `bash tests/infra/bluegreen_test.sh` still `21 passed, 0 failed`.
  - `docker compose -f docker-compose.prod.yml --env-file <test env> config -q` and `IMAGE_TAG=abc docker compose -f docker-compose.dev.yml --env-file <test env> config -q` → OK; without `RABBITMQ_PASSWORD` both refuse to start (`required variable RABBITMQ_PASSWORD is missing a value`). Workflow templates parse as YAML.
  - **Not run yet:** CI build of `metro-notifications`, live CD-Dev and CDE-Prod with the full stack (after merge to `main`).

- 2026-12-08 18:32 UTC, **live system test on the Dev VM** (`tests/system/e2e_disruption_notification.sh --fault`, images `48e339d`): `Result: 15 passed, 0 failed`. `SUB-S1`: notification with the same `X-Correlation-Id` after ~2 s (`NFR-PERF-02` < 60 s, `NFR-OBS-02`). `SUB-S3` / `NFR-AV-01`: with `metro-dev-notifications` stopped, `GET /api/v1/lines` = 200 and a new disruption = 201; after restart the waiting event was delivered in ~2 s. `FR-SUB-06` / `NFR-REL-02`: 1 notification per event. Full output: `docs/evidence/system-test-dev-2026-12-08.md`.

- 2026-12-09 (CI Run #46, `https://github.com/metroisjustabus-ase2627/metro-core/actions/runs/48263883839`): `Metro.Notifications.Tests` (`4/4` pre-F6) and `InterfaceContractTests.OutboxEvents_EmittedByScheduleAndDisruptionCommands_ConformToVersionedJsonSchemas` (passed against `docs/schemas/events/*.v1.schema.json` using real PostgreSQL `OutboxMessage` rows and `Metro.Messaging.Contracts` deserialization; **182 / 182 total passed**, `Static Analysis and Security Checks` = **success**).

- 2026-12-10 (**CI Run #55**, commit `3ae555e`, `https://github.com/metroisjustabus-ase2627/metro-core/actions/runs/48525357702`): `Metro.Notifications.Tests` **19/19 passed** against Testcontainers `postgres:16-alpine` (adding `NotificationsApiIntegrationTests` covering `/health`, `/swagger/v1/swagger.json`, `SubscriptionsController` CRUD/`409`/`403`, `NotificationsController` cross-passenger `403`, and `NotificationHistoryController`, plus `ResilienceAndTimeoutTests` for `NFR-REL-01`). Cobertura coverage for `Metro.Notifications` reached **84.8% line / 59.8% branch** (**199 / 199 total solution tests passed**, `Static Analysis and Security Checks` = **success**).

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity agent scaffolded `Metro.Messaging.Contracts`, `Metro.Infrastructure.RabbitMQ`, independent `Metro.Notifications` host/Dockerfile, EF Core `notifications` schema migration, and unit tests.
- Human review and significant decision(s): Removed password literals from design-time DbContext factories for Gitleaks compliance (`CON-DEP-05`); kept `Metro.Api` dependent only on PostgreSQL in `docker-compose.yml` to enforce `NFR-AV-01`.

## Limitations and reflection

- Live Dev VM RabbitMQ delivery, outage/recovery, and Outbox event schema conformance are verified (`system-test-dev-2026-12-08.md` + CI Run #46). Multi-container Prod VM verification remains coordinated with `CDE - Production`.
