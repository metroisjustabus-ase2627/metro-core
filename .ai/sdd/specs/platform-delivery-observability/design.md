# Feature Design — `platform-delivery-observability` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/platform-delivery-observability/`
- **Traces to:** `CON-CI-01..04`, `CON-DEP-01..05`, `CON-TST-01`, `CON-PRC-01..04`, `NFR-OBS-01..03`, `NFR-REL-01`, `NFR-PERF-01`, `NFR-SEC-03`, `ADR-004`, `ADR-005`

## 1. Architecture, Infrastructure Components, and Responsibilities

- **CI Pipeline (`.github/workflows/ci.yml`):**
  - `build`: .NET 10 restore, Release build, xUnit tests with Cobertura coverage + TRX artifact upload.
  - `quality`: `dotnet format whitespace --verify-no-changes`, .NET analyzers (`AnalysisLevel=latest`), blocking NuGet SCA (`--vulnerable --include-transitive`), Gitleaks OSS container scan (`CON-DEP-05`).
  - `artifact`: Build Only Once Docker Buildx build setting `APP_VERSION=${{ github.sha }}`; publishes `ghcr.io/metroisjustabus-ase2627/metro-core:<40-char-sha>` only on `main` pushes.
- **CD — Development VM (`.github/workflows/cd-dev.yml`):**
  - Triggered by `workflow_run` (`CI`, `branches: [main]`) **guarded by** `event == 'push' && head_repository.full_name == github.repository` or `workflow_dispatch`.
  - Regex-validates `IMAGE_TAG` (`^[0-9a-f]{40}$`), deploys exact SHA on the DEI Dev self-hosted runner (`CON-DEP-03`), verifies `GET /health` (`Healthy` + SHA), and rolls back to `PREVIOUS_TAG` on failure.
- **CDE — Production VM (`.github/workflows/cd-prod.yml`):**
  - Manual `workflow_dispatch` with 40-char SHA regex check, gated behind GitHub `production` environment required reviewers (`CON-CI-03`).
  - Target Prod topology (`PLT-T04`, `PLT-D1`, `ADR-004`): **Blue-Green** slots (`metro-prod-api-blue:8081` and `metro-prod-api-green:8082`) behind Nginx TLS (`NFR-SEC-03`). Inactive slot starts new SHA, passes `/health` + SHA + smoke tests, Nginx reloads upstream atomically, and old slot remains warm for instant rollback (`CON-CI-04`).
- **Observability & Resilience (`Metro.Api` & `infra/observability/`):**
  - `HealthController` (`GET /health`, `NFR-OBS-01`): reports `Status`, `Version` (`APP_VERSION`), `Environment`, and dependency health checks (PostgreSQL, RabbitMQ).
  - `CorrelationIdMiddleware` (`NFR-OBS-02`, planned `PLT-T06`): reads/generates `X-Correlation-Id`, adds it to response headers, `ILogger.BeginScope`, and outgoing `OutboxMessage.CorrelationId`.
  - Synchronous HTTP resilience (`NFR-REL-01`, planned `PLT-T08`): `Microsoft.Extensions.Http.Resilience` / Polly policy enforcing per-attempt timeout `<= 5 s`, max `3` retries with jittered backoff, and total timeout `<= 20 s` (plus Nginx `proxy_read_timeout 5s` / `proxy_connect_timeout 5s`).
  - Metrics & Alerting (`NFR-OBS-03`, planned `PLT-T06`): OpenTelemetry/Prometheus `/metrics` exporter + Prometheus + Grafana + RabbitMQ/PostgreSQL exporters + at least one alert rule (e.g., 5xx rate > 5% or RabbitMQ queue depth > 100 for 2 min).
- **Reproducible VM Provisioning (`infra/bootstrap-vm.sh`, `docker-compose.{dev,prod}.yml`):**
  - Installs Docker Engine + Compose v2, configures UFW firewall, creates `/opt/metro-core` and `/opt/metro-web`, enforces mandatory secrets via `${VAR:?}` without committing `.env.*`.

## 2. Interfaces, Cross-Boundary Interactions, and Pipeline Flow

| Boundary | Interaction Type | Protocol / Contract | Failure Case & Handling |
| --- | :---: | --- | --- |
| GitHub Actions `ci.yml` -> GHCR | Synchronous | OCI Registry HTTPS (`packages: write`) | Only `main` pushes publish; PRs validate Dockerfile without pushing. |
| GitHub Actions `cd-dev.yml` -> DEI Dev Runner | Outbound poll (HTTPS 443) | GitHub Actions Runner (`CON-DEP-03`) | Fork PR blocked by `event == 'push'` & `head_repository` check; bad `/health` triggers auto-rollback. |
| Nginx TLS Proxy -> `Metro.Api` Blue/Green slots | Synchronous | HTTP/1.1 (`proxy_connect_timeout 5s`, `proxy_read_timeout 5s`) | Inactive slot failing `/health` never receives live traffic; instant switchback to previous warm slot (`CON-CI-04`). |
| `Metro.Api` / `Metro.Notifications` -> Prometheus / Grafana | Pull scrape | HTTP `/metrics` on internal Docker network | Alert rule fires on sustained error-rate spike or dead-letter/queue backlog (`NFR-OBS-03`). |

```mermaid
flowchart LR
    PUSH["Push / PR"] --> CI["ci.yml (CI): Build + Tests + Format + Analyzers + SCA + Gitleaks"]
    CI -->|"main push only"| GHCR["GHCR Immutable Image (:40-char-sha)"]
    GHCR -->|"workflow_run push+same-repo"| CDDEV["cd-dev.yml (CD): DEI Dev Runner + /health SHA + Rollback"]
    CDDEV -->|"Manual dispatch + Prod Approval Gate"| CDPROD["cd-prod.yml (CDE): Blue-Green Slot Start -> /health + Smoke -> Nginx Switch / Instant Rollback"]
```

## 3. Design Decisions, Alternatives Considered, Assumptions, and Unresolved Questions

| Decision Area | Chosen Design | Alternative Considered | Rationale | Status |
| --- | --- | --- | --- | --- |
| Prod Deployment Strategy (`CON-DEP-04`) | **Blue-Green via Nginx upstream switch** (`blue:8081` / `green:8082`) | Big Bang / in-place Docker Compose recreate | Big Bang/recreate incurs downtime and `CON-DEP-04` mandates rolling/blue-green/canary/shadow/A-B; Blue-Green gives zero downtime and instant rollback on a single DEI VM | Confirmed (`ADR-004`) |
| Hosting (`ADR-004`) | Two DEI Ubuntu VMs (Dev + Prod) with Docker Compose | GitHub Pages for `metro-web` | GitHub Pages violates Build Only Once, container-only deployment (`CON-DEP-01`), and VM dev/prod parity | Confirmed (`ADR-004`) |
| Workflow security | Strict `workflow_run` origin/event guard + SHA regex validation + `env:` quarantine + `.github/CODEOWNERS` | Unchecked `workflow_run` / `pull_request_target` | Prevents fork pwn-requests and shell injection on privileged self-hosted runners | Confirmed (`PLT-T03`) |
| Outbound HTTP resilience (`NFR-REL-01`) | `Microsoft.Extensions.Http.Resilience` (`<= 5 s` attempt timeout, `<= 3` retries, `<= 20 s` total) + Nginx upstream timeouts | Default `HttpClient` 100 s timeout with no retry cap | Guarantees bounded failure (`<= 20 s`) and prevents thread exhaustion | Proposed — pending implementation (`PLT-T08`) |

## 4. Failure Handling, Security, and Consistency Considerations

- **CI/CD anti-pwn-request hardening:** Zero `pull_request_target` triggers; `cd-dev.yml` checks `github.event.workflow_run.event == 'push'` and `github.event.workflow_run.head_repository.full_name == github.repository`; `cd-dev.yml` and `cd-prod.yml` validate `IMAGE_TAG` against `^[0-9a-f]{40}$` before checkout or shell execution; `ci.yml` passes `steps.meta.outputs.tags` via `env:`.
- **Agent-config and governance protection:** `.github/CODEOWNERS` requires independent review on `.github/workflows/`, `CODEOWNERS`, `AGENTS.md`, `CLAUDE.md`, `docs/spec/`, `docs/adr/`, `docs/traceability.json`, `.ai/steering/`, `.ai/sdd/`, `.ai/prompts/`, `.cursor/`, and `.claude/`.
- **Zero secrets in Git (`CON-DEP-05`):** Gitleaks scans HEAD and commit ranges in every CI run; `.env.dev`/`.env.prod` live only on VMs.
