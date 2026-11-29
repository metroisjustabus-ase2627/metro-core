# Feature Specification — `platform-delivery-observability` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/platform-delivery-observability/`
- **Parent system spec:** `docs/spec/requirements.md` v2 (`CON-CI-01..04`, `CON-DEP-01..05`, `CON-TST-01`, `CON-PRC-01..04`, `NFR-OBS-01..03`, `NFR-REL-01`, `NFR-PERF-01`, `NFR-SEC-03`)
- **Related ADRs:** `docs/adr/ADR-004-vm-deployment-and-ci-cde-cd-separation.md`, `docs/adr/ADR-005-specifications-artifacts-vs-prompts.md`
- **Status:** Reviewed (PL6)

## 1. Scope and Boundaries

Governs the cross-cutting engineering platform: CI/CDE/CD separation (`ci.yml`, `cd-dev.yml`, `cd-prod.yml`), DEI Virtual Machine deployment (`infra/bootstrap-vm.sh`, `docker-compose.{dev,prod}.yml`), Build Only Once immutable GHCR artifacts, health/observability (`NFR-OBS-01..03`), workflow/review security (`PL8`), and SDD process governance (`ADR-005`).

- **In scope:** Automated CI build/test/lint/SCA/Gitleaks/image (`CON-CI-01..02`), automated CD to Dev VM (`CON-DEP-02`, `CON-DEP-03`), gated CDE promotion to Prod VM with rollback (`CON-CI-03`, `CON-CI-04`, `CON-DEP-04`), secret hygiene (`CON-DEP-05`), `CODEOWNERS` & pwn-request hardening (`PL8`), `/health` + correlation IDs + metrics (`NFR-OBS-01..03`), and SDD/AI logging (`CON-PRC-01..04`).
- **Out of scope:** Multi-region clustering / beyond-target load (`docs/spec/requirements.md` §7), GitHub Pages static deployment (explicitly rejected per `ADR-004`).

## 2. Requirements (EARS + Origin)

| ID | Statement (EARS) | Source | Origin | Pri |
| --- | --- | --- | :---: | :---: |
| `CON-CI-01` / `CON-CI-02` | On every push/PR to protected/feature branches, CI shall build, run unit tests with coverage, run static analysis/format/SCA/Gitleaks checks, and publish one immutable GHCR image tagged with the exact commit SHA (`APP_VERSION` visible on `GET /health`). | SRC-14 | S | Must |
| `CON-CI-03` / `CON-CI-04` | Deployment to Dev VM (`cd-dev.yml`) shall run automatically only after green CI on `main`; promotion to Prod VM (`cd-prod.yml`) shall require manual approval (`environment: production`), verify `/health` + commit SHA, and automatically roll back to `PREVIOUS_TAG` on failure. | SRC-14, SRC-15 | S | Must |
| `CON-DEP-01..05` | All components shall run in Docker containers across separate Dev and Prod DEI Ubuntu VMs provisioned via `infra/bootstrap-vm.sh`, hosting a self-hosted runner (`CON-DEP-03`), using a defined deployment strategy (`CON-DEP-04`), and storing zero secrets in Git (`CON-DEP-05`). | SRC-15 | S | Must |
| `NFR-OBS-01` | Every service shall expose `GET /health` reporting its own state, dependency checks (PostgreSQL, RabbitMQ), environment, and deployed `APP_VERSION` commit SHA. | SRC-15, SRC-17 | D | Must |
| `NFR-OBS-02` / `NFR-OBS-03` | Services shall emit structured JSON logs carrying `Correlation-Id` across HTTP and AMQP boundaries, and Production shall collect request rate, error rate, latency, and queue depth with a dashboard and at least one alert rule. | SRC-17 | D + T | Must |
| `NFR-REL-01` / `NFR-PERF-01` / `NFR-SEC-03` | Synchronous inter-component HTTP calls shall enforce `<= 5 s` timeout and `<= 3` retries; production consultation p95 latency at 50 concurrent users shall be `<= 500 ms` (`k6`); production browser traffic shall use HTTPS. | SRC-12, SRC-15 | S + T (D-08) | Must/Should |

## 3. Acceptance Scenarios (Given / When / Then)

```gherkin
Scenario: PLT-S1 — CI blocks vulnerable/unformatted/failing code and produces SHA-tagged GHCR image (CON-CI-01, CON-CI-02)
  Given a push to main passing build, xUnit tests, dotnet format, .NET analyzers, NuGet SCA, and Gitleaks
  When the artifact job completes
  Then ghcr.io/metroisjustabus-ase2627/metro-core:<commit-sha> is published
  And no deployment runs inside ci.yml (CI/CD separation)

Scenario: PLT-S2 — Failed deployment health/SHA check triggers automatic rollback (CON-CI-04)
  Given Dev or Prod VM running working image SHA_1
  When cd-dev.yml or cd-prod.yml deploys broken image SHA_2 whose /health check fails or returns wrong SHA
  Then the deployment workflow automatically restores SHA_1 via docker compose up -d and exits non-zero

Scenario: PLT-S3 — Production promotion requires human approval and DEI VM hosts HTTPS + observability (CON-CI-03, NFR-SEC-03, NFR-OBS-03)
  Given SHA_1 verified in Dev VM
  When CDE workflow cd-prod.yml is triggered for SHA_1
  Then GitHub pauses at the production environment approval gate before contacting the Prod VM
```

## 4. Assumptions, Decisions and Open Questions

| ID | Type | Statement | Reason | Status |
| --- | --- | --- | --- | --- |
| `PLT-D1` | Decision | Production deployment strategy (`CON-DEP-04`): **Compose recreate-with-health-rollback** (or **Blue-Green upstream swap via Nginx reverse proxy** once two ports/upstreams are active on the DEI Prod VM), justified in `ADR-004` + final report. | Matches single-VM DEI resource footprint while guaranteeing automated health verification and instant rollback (`CON-CI-04`). | Accepted (`ADR-004`) |
| `PLT-D2` | Decision | Self-hosted GitHub Actions runners run as systemd services on the DEI VMs connecting outbound over HTTPS (443), avoiding inbound SSH exposure behind the DEI firewall. | Follows `infra/bootstrap-vm.sh` and `CON-DEP-03`. | Accepted (`ADR-004`) |
