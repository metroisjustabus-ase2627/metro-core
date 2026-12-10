# Metro Core (`metro-core`)

Distributed .NET 10 backend and supporting infrastructure for **MetroIsJustABus**, implemented with **Clean Architecture + CQRS**, **Transactional Outbox**, **RabbitMQ AMQP**, and an independently deployable **Notifications service** (`Metro.Notifications`).

---

## Architecture

The solution consists of **16 projects** (`src/` + `tests/`), enforcing strict outside-to-inside Clean Architecture dependencies (`Domain` has zero framework dependencies) and physical separation between the core domain API and notification processing (`ADR-001`, `ADR-002`):

```text
src/
├── Presentation/
│   └── Metro.Api                              # Core REST API (OpenAPI v1, JWT, /health, /metrics, CORS, Rate Limiting)
├── Application/
│   └── Metro.Application                      # MediatR commands/queries, FluentValidation pipeline, DTOs, ApiResult<T>
├── Domain/
│   ├── Metro.Domain                           # Aggregates, domain services, enums, repository abstractions
│   └── Metro.Shared                           # Shared entity & IUnityOfWork abstractions
├── Shared/
│   └── Metro.Messaging.Contracts              # Versioned event contracts (disruption.changed.v1, network.changed.v1)
├── Infrastructure/
│   ├── Metro.Infrastructure.PostgreSQL        # EF Core writes, CHECK/UNIQUE constraints, migrations, atomic occupancy upsert
│   ├── Metro.Infrastructure.PostgreSQL.Dapper # Parameterized Dapper read repositories + DateOnly/TimeOnly handlers
│   ├── Metro.Infrastructure.RabbitMQ          # RabbitMQ publisher + OutboxRelayBackgroundService (fault-isolated)
│   ├── Metro.Infrastructure.Auth              # PBKDF2-SHA256 hashing & HS256 JWT token issuance (Passenger / Staff)
│   ├── Metro.Infrastructure.Email             # MailKit SMTP delivery
│   └── Metro.Infrastructure.File              # Local file storage
└── Notifications/
    └── Metro.Notifications                    # Independent container & PostgreSQL schema (notifications), AMQP consumer + DLQ,
                                               # dual-layer deduplication, subscriptions/inbox/history APIs, PostgreSQL + RabbitMQ /health

tests/
├── Metro.Domain.Tests                         # 43 domain invariant unit tests
├── Metro.Application.Tests                    # 66 CQRS handler, validation, idempotency, and policy unit tests
├── Metro.Notifications.Tests                  # 19 unit, RabbitMQ health probe, NFR-REL-01 timeout, and Testcontainers API tests
├── Metro.Integration.Tests                    # 71 Testcontainers PostgreSQL integration, OpenAPI/JSON-Schema contract, and RBAC tests
├── infra/                                     # Offline Blue-Green (27 tests) and Notifications deploy (22 tests) shell suites
└── system/                                    # Live multi-container E2E & fault-isolation script (15 checks)
```

### Request & Event Flow

- **Writes (Commands):** Controller → MediatR → `ValidationBehavior` (FluentValidation) → Handler → EF Core + `IUnityOfWork` (persisting domain state and `OutboxMessage` atomically in PostgreSQL).
- **Reads (Queries):** Controller → MediatR → Dapper parameterized SQL repositories (computing daily trips on read with disruption overlays and occupancy levels).
- **Async Messaging (`NFR-AV-01`, `NFR-REL-02`, `NFR-REL-03`):** `OutboxRelayBackgroundService` polls unpublished outbox rows every 2 s and publishes persistent messages to RabbitMQ (`metro.events` topic exchange). `Metro.Notifications` consumes `notifications.events` (with `notifications.dlq` dead-lettering) idempotently using `ProcessedMessage(MessageId)` and unique `(SourceMessageId, OwnerUserId)` constraints.

---

## Local Commands

```bash
# Build & test the entire solution (Release + .NET Analyzers)
dotnet restore Metro.sln
dotnet build Metro.sln --no-restore -c Release -p:EnableNETAnalyzers=true -p:AnalysisLevel=latest
dotnet test Metro.sln --no-build -c Release

# Quality & security gates
dotnet format whitespace Metro.sln --no-restore --verify-no-changes
dotnet list Metro.sln package --vulnerable --include-transitive

# Offline deployment & rollback test suites
bash tests/infra/bluegreen_test.sh
bash tests/infra/notifications_deploy_test.sh

# Run full local distributed stack (PostgreSQL + RabbitMQ + Metro.Api :8080 + Metro.Notifications :8081)
docker compose up --build -d
```

---

## CI / CD / CDE, Blue-Green Deployment & Observability

Workflows are separated into three pipelines plus a metrics exporter (`ADR-004`):

1. **CI (`.github/workflows/ci.yml`):** Release build, all xUnit unit/integration/contract tests (199/199 passing on CI Run #55 with Cobertura coverage — 84.8% line coverage on `Metro.Notifications`, 79.3% on `Metro.Integration.Tests`), `dotnet format whitespace`, `.NET Analyzers`, blocking NuGet SCA, Gitleaks secret scan (`CON-DEP-05`), and Build-Only-Once GHCR image publishing (`metro-core:<sha>` and `metro-notifications:<sha>`).
2. **CD — Development VM (`.github/workflows/cd-dev.yml`):** Runs automatically on the `dev` self-hosted runner (`metro-dev`, `10.17.0.231`) after green CI on `main`, pulls both SHA-tagged images (`docker-compose.dev.yml`), validates `/health` + exact SHA on API (`:8080`) and Notifications (`:8090`), and rolls back automatically on failure.
3. **CDE — Production VM (`.github/workflows/cd-prod.yml`):** Manual `workflow_dispatch` gated by GitHub `production` environment required reviewers (`prod` self-hosted runner on `metro-prod`, `10.17.0.232`). Runs `infra/deploy-notifications.sh` first, then `infra/deploy-bluegreen.sh` (Nginx `:8080` fronting `blue:8081` and `green:8082` slots) with `/health` + SHA gates and automatic rollback.
4. **Observability (`infra/observability/`):** Structured JSON console logs with end-to-end `X-Correlation-Id` across HTTP and AMQP, Prometheus `/metrics` (`prometheus-net.AspNetCore`), Grafana dashboard, and tested alert rules (`MetroApiDown`, `MetroApiHighErrorRate`).

---

## Engineering Specifications & Documentation

- **System Requirements & Decisions:** [`docs/spec/requirements.md`](docs/spec/requirements.md) (71 requirements), [`.ai/sdd/decision-log.md`](.ai/sdd/decision-log.md), [`docs/traceability.json`](docs/traceability.json)
- **ADRs & Schemas:** [`docs/adr/`](docs/adr/), [`docs/schemas/events/`](docs/schemas/events/), [`docs/architecture/architecture.mmd`](docs/architecture/architecture.mmd)
- **SDD Feature Specs & Validation:** [`.ai/steering/`](.ai/steering/), [`.ai/sdd/specs/`](.ai/sdd/specs/) (9 feature folders)
- **AI Session Telemetry & Evidence:** [`.ai/logs/summary.md`](.ai/logs/summary.md), [`docs/evidence/`](docs/evidence/), [`docs/runbooks/dei-vm-setup.md`](docs/runbooks/dei-vm-setup.md)
- **Final Report Artifacts:** [`docs/report/final-report.tex`](docs/report/final-report.tex), [`docs/report/final-report.pdf`](docs/report/final-report.pdf), [`docs/report/system-design.md`](docs/report/system-design.md), [`docs/report/ai-errors-and-lessons-daniel.md`](docs/report/ai-errors-and-lessons-daniel.md)
