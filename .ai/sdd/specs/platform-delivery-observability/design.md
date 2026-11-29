# Feature Design — `platform-delivery-observability` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/platform-delivery-observability/`
- **Traces to:** `CON-CI-01..04`, `CON-DEP-01..05`, `CON-TST-01`, `NFR-OBS-01..03`, `ADR-004`, `ADR-005`

## 1. CI / CD / CDE Architecture (`ADR-004`, `T03`)

```mermaid
flowchart LR
    PUSH["Push / PR"] --> CI["ci.yml (CI): Build + Unit Tests + Format + Analyzers + SCA + Gitleaks"]
    CI -->|"main push only"| GHCR["GHCR Immutable Image (:commit-sha)"]
    GHCR -->|"workflow_run success"| CDDEV["cd-dev.yml (CD): Auto Deploy Dev VM + /health SHA check + Rollback"]
    CDDEV -->|"Manual trigger + Approval Gate"| CDPROD["cd-prod.yml (CDE): Deploy Same :commit-sha to Prod VM + Smoke + Rollback"]
```

- **Build Only Once (`T03`):** `ci.yml` compiles and packages the image once (`APP_VERSION=${{ github.sha }}`); `cd-dev.yml` and `cd-prod.yml` only pull and run that immutable digest/tag.
- **Workflow Security & Governance (`PL8`):**
  - Zero `pull_request_target` triggers; no untrusted `github.event.*` inputs interpolated directly in `run:` scripts.
  - `.github/CODEOWNERS` protects `.github/workflows/`, `CODEOWNERS`, `Dockerfile`, `docker-compose*.yml`, `infra/`, `docs/spec/`, `docs/adr/`, and `.ai/`.
- **Observability Stack (`NFR-OBS-01..03`):**
  - `GET /health` (`HealthController`) checks PostgreSQL (+ RabbitMQ once added) and exposes `Version` + `Environment`.
  - Correlation ID middleware reads/generates `X-Correlation-Id` and injects it into structured JSON logging scopes and outgoing RabbitMQ `OutboxMessage` headers (`NFR-OBS-02`).
  - Reverse proxy (Nginx/Caddy on DEI Prod VM) terminates TLS/HTTPS (`NFR-SEC-03`), while Prometheus + Grafana (or cAdvisor/PostgreSQL/RabbitMQ exporters) expose request rate, error rate, p95 latency, queue depth, and alert rule (`NFR-OBS-03`).

## 2. Reproducible VM Infrastructure (`CON-DEP-02`, `CON-DEP-03`)

- `infra/bootstrap-vm.sh <dev|prod>`: installs Docker Engine + Compose v2, creates `/opt/metro-core` and `/opt/metro-web`, configures UFW firewall rules, and guides self-hosted runner + `.env.<env>` setup.
- `docker-compose.dev.yml` & `docker-compose.prod.yml`: isolated bridge networks, `unless-stopped` restart policies, persistent named volumes (`metro_dev_pgdata`, `metro_prod_pgdata`), and mandatory env validation (`:?`).
