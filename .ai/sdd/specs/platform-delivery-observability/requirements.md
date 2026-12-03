# Feature Specification — `platform-delivery-observability` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/platform-delivery-observability/`
- **Parent system spec:** `docs/spec/requirements.md` v2 (`CON-CI-01..04`, `CON-DEP-01..05`, `CON-TST-01`, `CON-PRC-01..04`, `NFR-OBS-01..03`, `NFR-REL-01`, `NFR-PERF-01`, `NFR-SEC-03`; decision `D-08`)
- **Related ADRs:** `docs/adr/ADR-004-vm-deployment-and-ci-cde-cd-separation.md`, `docs/adr/ADR-005-specifications-artifacts-vs-prompts.md`
- **Status:** Approved 2026-12-03 — team sign-off: proposals by Pepe and Daniel accepted by Filippo (majority of the team); see `.ai/sdd/decision-log.md`

## 1. Feature Description, User Stories, and Context

Governs the cross-cutting engineering platform for `metro-core`: separated CI / CD (Dev) / CDE (Prod) pipelines (`ADR-004`), reproducible containerized DEI Virtual Machine infrastructure (`CON-DEP-01..05`), Blue-Green production deployment (`CON-DEP-04`), Build Only Once immutable GHCR artifacts (`CON-CI-02`), workflow security & code review governance, resilience timeouts (`NFR-REL-01`), consultation load performance (`NFR-PERF-01`), TLS transport (`NFR-SEC-03`), observability (`NFR-OBS-01..03`), automated test pyramid (`CON-TST-01`), and SDD + AI telemetry governance (`CON-PRC-01..04`).

### User Stories
- **US-PLT-01:** As a **Developer / Maintainer**, I want CI to automatically run build, tests, formatting, static analysis, vulnerability checks, and secret scanning before publishing a single commit-SHA container image, so that defective or insecure changes never reach Dev or Production.
- **US-PLT-02:** As an **Operator**, I want automated CD to the DEI Dev VM and manually gated Blue-Green CDE to the DEI Prod VM with `/health` + SHA verification and automatic rollback, so that releases have zero downtime and broken releases recover automatically.
- **US-PLT-03:** As an **Operator / Evaluator**, I want `/health` dependency reporting, `X-Correlation-Id` structured logs, production metrics + alert rule, and complete SDD/AI traceability artifacts, so that failures can be diagnosed rapidly and engineering rigor is auditable.

### Supporting Project Statement Passages (`v1.1`, 2026-11-17)
- **Communication and Integration [`SRC-12`]:** *"synchronous and asynchronous communication, failures, retries, duplicates, consistency"*.
- **Testing and Verification [`SRC-13`]:** *"unit, integration, system, interface, static analysis, failure and recovery tests"*.
- **CI/CDE/CD [`SRC-14`]:** *"build, test, quality checks, versioned artifacts, gates, traceability"*.
- **Deployment and Infrastructure [`SRC-15`]:** *"dev and prod environments, self-hosted runner, containers, deployment strategy, secrets, persistent data"*.
- **AI-Assisted and Agentic Engineering [`SRC-16`]:** *"AI used across the lifecycle; evidence of delegated tasks, human intervention, validation and rework"*.
- **Project Phases — Deployment and Monitoring [`SRC-17`]:** *"monitoring and observability mechanisms"* to detect and diagnose failures.
- **Milestone 1 Feedback [`FB-M1`]:** *"log the prompts; correct FR and NFR; state what is out of scope; deeper specification framework"*.

### Actors, Inputs, Outputs, and External Dependencies
- **Actors:** `Developer`, `Code Owner / Reviewer` (`.github/CODEOWNERS`), `Release Approver` (GitHub `production` environment reviewer), `CI/CD Runner` (GitHub-hosted + DEI Dev/Prod self-hosted runners).
- **Inputs:** Git pushes/PRs, `workflow_dispatch` `image_tag` (40-char lowercase Git SHA), `.env.dev`/`.env.prod` (outside Git), `.ai/logs/sessions/*.jsonl`, `k6` load profiles.
- **Outputs:** Immutable GHCR images (`ghcr.io/metroisjustabus-ase2627/metro-core:<sha>`), Cobertura coverage & TRX test artifacts, `/health` JSON payloads, structured JSON logs with `X-Correlation-Id`, Prometheus/Grafana metrics & alert notifications, `.ai/logs/summary.md`, `docs/traceability.json`.
- **External components / interfaces:** GitHub Actions + GHCR, DEI Ubuntu VMs (`my.dei.uc.pt`), Docker Engine + Compose v2, Nginx TLS reverse proxy (Blue-Green slots), Prometheus + Grafana, Gitleaks OSS container.

### Scope and Boundaries
- **In scope:** All 20 cross-cutting requirements listed in §2 (`CON-CI-01..04`, `CON-DEP-01..05`, `CON-TST-01`, `CON-PRC-01..04`, `NFR-OBS-01..03`, `NFR-REL-01`, `NFR-PERF-01`, `NFR-SEC-03`) plus GitHub Actions workflow & `CODEOWNERS` security hardening.
- **Out of scope:** Multi-region clustering / HA beyond a single DEI Prod VM, loads above 50 concurrent users (`docs/spec/requirements.md` §7), and GitHub Pages static deployment (rejected in `ADR-004`).

## 2. Requirements (EARS + Origin, ISO/IEC/IEEE 29148 — Singular)

| ID | Statement (EARS) | Source | Origin | Pri |
| --- | --- | --- | :---: | :---: |
| `CON-CI-01` | On every push or pull request to tracked branches, the CI pipeline shall automate build, unit/integration/system tests, formatting, static analysis, NuGet vulnerability scanning, secret scanning, and image packaging (`ci.yml`), while separate workflows handle Dev CD (`cd-dev.yml`) and Prod CDE (`cd-prod.yml`). | SRC-14 | S | Must |
| `CON-CI-02` | Every successful CI run on `main` shall publish one immutable GHCR Docker image tagged with the exact 40-character commit SHA (`APP_VERSION`), traceable from commit to GHCR artifact to `GET /health`. | SRC-14 | S | Must |
| `CON-CI-03` | Automated validation gates (green CI jobs + GitHub `production` environment manual approval) shall block promotion to Production whenever tests, quality checks, security scans, or system validation fail. | SRC-14 | S | Must |
| `CON-CI-04` | Every deployment to Dev or Prod shall validate `GET /health` (`status == "Healthy"` and `version == IMAGE_TAG`) plus smoke checks, and if validation fails, then the workflow shall automatically roll back to the previous healthy SHA and exit non-zero. | SRC-14, SRC-15 | S | Must |
| `CON-DEP-01` | Every application component (`metro-web`, `metro-core`, `metro-notifications`) and supporting service (`PostgreSQL`, `RabbitMQ`, observability stack) shall run inside Docker containers. | SRC-15 | S | Must |
| `CON-DEP-02` | Development and Production environments shall run on separate DEI Ubuntu VMs provisioned reproducibly from version-controlled configuration (`infra/bootstrap-vm.sh`, `docker-compose.{dev,prod}.yml`). | SRC-15 | S | Must |
| `CON-DEP-03` | The Development DEI VM shall host a GitHub Actions self-hosted runner that executes integration/system tests and Dev deployments. | SRC-15 | S | Must |
| `CON-DEP-04` | Production shall deploy releases using a justified **Blue-Green** strategy (`PLT-D1`, `ADR-004`) via Nginx upstream switching between two container slots (`blue:8081` and `green:8082`) rather than Big Bang container recreation. | SRC-15 | S + T (PLT-D1) | Must |
| `CON-DEP-05` | Configuration, persistent volumes, networks, and service dependencies shall be version-controlled; secrets shall reside solely in `.env.dev`/`.env.prod` outside Git and GitHub Secrets, verified by automated Gitleaks scanning in CI. | SRC-15 | S | Must |
| `CON-TST-01` | The project shall automate unit, integration, system/E2E, interface (OpenAPI/event contract), failure-and-recovery, static analysis, load (`k6`), and security (SCA/Gitleaks/RBAC) checks in CI/CD. | SRC-13 | S | Must |
| `CON-PRC-01` | AI agents and LLMs shall be used across the lifecycle while treating every generated artifact as unverified until reviewed by a human and validated by executable checks (`.github/CODEOWNERS`, `.status` gates). | SRC-16 | S | Must |
| `CON-PRC-02` | Every significant AI interaction shall be logged in `.ai/logs/sessions/<member>/*.jsonl` (tool, model, prompt, changed files, human decision) and aggregated via `node .ai/logs/tools/report.mjs` into `.ai/logs/summary.md`. | SRC-16, FB-M1 | S | Must |
| `CON-PRC-03` | End-to-end traceability from project source to requirement ID, design element, task ID, test, and code artifact shall be maintained in every feature `review.md` and in `docs/traceability.json`. | SRC-14, SRC-16 | S | Must |
| `CON-PRC-04` | Specifications shall follow the team's SDD workflow (`.ai/steering/*` + `.ai/sdd/specs/<feature>/{.status,requirements,design,tasks,review,validation}.md`), where the specification prevails over code (SDD Rule #1). | FB-M1 | S | Must |
| `NFR-OBS-01` | Every application service (`metro-core`, `metro-notifications`) shall expose `GET /health` returning HTTP `200 Healthy` (or `503 ServiceUnavailable`), dependency check statuses (PostgreSQL, RabbitMQ), environment name, and exact `APP_VERSION` commit SHA. | SRC-15, SRC-17 | D | Must |
| `NFR-OBS-02` | Every service shall write structured JSON logs containing a `CorrelationId` (`X-Correlation-Id` HTTP header propagated into AMQP `OutboxMessage` headers) so a single user action can be traced end-to-end across components. | SRC-17 | D | Must |
| `NFR-OBS-03` | The Production environment shall collect request rate, error rate, p95 latency, and RabbitMQ queue depth, display them on a Grafana dashboard, and define at least one tested alert rule. | SRC-17 | S + T | Must |
| `NFR-REL-01` | Every synchronous outbound call between components (including reverse-proxy upstream calls and SMTP/HTTP clients) shall enforce a timeout of at most `5 s` and at most `3` retries, terminating with a defined error within `<= 20 s` and never hanging (`D-08`). | SRC-12 | S + T (D-08) | Must |
| `NFR-PERF-01` | Under 50 concurrent virtual users in the Production environment, consultation endpoints (`GET /api/v1/lines*`, `/trips*`) shall achieve a 95th-percentile latency of at most `500 ms` (`D-08`), verified by a `k6` report. | — | T (D-08) | Should |
| `NFR-SEC-03` | All Production browser traffic to `metro-web` and proxied API routes shall be encrypted over HTTPS (TLS terminated at Nginx on the DEI Prod VM). | SRC-15 | T | Should |

## 3. Acceptance Scenarios (Given / When / Then)

```gherkin
Scenario: PLT-S1 — CI blocks defective/secret-leaking code and produces one SHA-tagged GHCR image (CON-CI-01, CON-CI-02, CON-DEP-05)
  Given a push to main passing build, xUnit tests, dotnet format, .NET analyzers, NuGet SCA, and Gitleaks
  When the artifact job completes
  Then ghcr.io/metroisjustabus-ase2627/metro-core:<40-char-sha> is published once
  And no deployment runs inside ci.yml

Scenario: PLT-S2 — Blue-Green failed health/SHA check triggers automatic rollback (CON-CI-04, CON-DEP-04, NFR-OBS-01)
  Given Production VM running healthy image SHA_1 in active slot "blue"
  When cd-prod.yml starts broken image SHA_2 in inactive slot "green" and /health fails or reports Version != SHA_2
  Then Nginx does NOT switch production traffic to "green"
  And "green" is stopped while "blue" (SHA_1) continues serving uninterrupted and the job exits non-zero

Scenario: PLT-S3 — Production promotion requires human approval and serves over HTTPS with observability (CON-CI-03, CON-DEP-02, CON-DEP-03, NFR-SEC-03, NFR-OBS-03)
  Given SHA_1 verified by the self-hosted runner in the DEI Dev VM
  When CDE workflow cd-prod.yml is dispatched with image_tag = SHA_1
  Then GitHub pauses at the "production" environment manual approval gate before contacting the Prod VM
  And after promotion, HTTPS requests succeed and Grafana displays request rate, error rate, latency, and queue depth with an active alert rule

Scenario: PLT-S4 — Synchronous inter-component timeout prevents hanging calls (NFR-REL-01)
  Given a simulated dependency delaying responses by 10 seconds
  When an outbound synchronous HTTP client call executes with the configured resilience policy (<= 5 s timeout, <= 3 retries)
  Then the caller receives a defined structured error response within <= 20 s and never hangs

Scenario: PLT-S5 — Process, traceability, and workflow security governance checks pass (CON-TST-01, CON-PRC-01..04)
  Given branch feature/sdd-specifications-and-fixes
  When repository audit scripts run against docs/spec/requirements.md, .ai/sdd/specs/, docs/traceability.json, .github/CODEOWNERS, and .github/workflows/
  Then all 71 requirements are mapped 1-to-1 in docs/traceability.json, all 9 feature folders contain complete SDD artifacts (`.status`, requirements, design, tasks, review, validation), and workflows enforce anti-pwn-request protections
```

## 4. Assumptions, Team Decisions, and Open Questions

| ID | Type | Statement | Reason | Status |
| --- | --- | --- | --- | --- |
| `PLT-D1` | Decision | Production deployment strategy (`CON-DEP-04`): **Blue-Green via Nginx upstream switch** (`blue:8081` / `green:8082` on DEI Prod VM). Big Bang / in-place Docker Compose recreate is explicitly rejected for Production (downtime, blast radius, and `CON-DEP-04` compliance) and permitted only on Dev VM for rapid iteration. | Satisfies `CON-DEP-04` (requires rolling/blue-green/canary/shadow/A-B), achieves zero downtime on a single DEI VM, and gives instant rollback (`CON-CI-04`). | Confirmed (`ADR-004` updated) |
| `PLT-D2` | Decision | Self-hosted GitHub Actions runners run as systemd services on DEI VMs connecting outbound over HTTPS (443), avoiding public inbound SSH behind the DEI firewall. | Matches `infra/bootstrap-vm.sh` and `CON-DEP-03`. | Confirmed (`ADR-004`) |
| `PLT-D3` | Decision | GitHub Actions workflow security baseline: no `pull_request_target`, `workflow_run` in `cd-dev.yml` verifies `event == 'push'` and `head_repository.full_name == github.repository`, `IMAGE_TAG` is regex-validated (`^[0-9a-f]{40}$`), all outputs pass via `env:`, and `.github/CODEOWNERS` guards workflows, infra, specs, and `.ai/` rules. | Prevents fork pwn-requests, command/script injection, and unreviewed changes to CI/CD or AI instruction files. | Confirmed |
