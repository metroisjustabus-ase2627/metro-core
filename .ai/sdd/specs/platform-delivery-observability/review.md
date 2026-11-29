# Specification Review — `platform-delivery-observability` (`metro-core`, PL6)

- **Feature folder:** `.ai/sdd/specs/platform-delivery-observability/`
- **Reviewed artifacts:** `requirements.md`, `design.md`, `tasks.md`, `docs/spec/requirements.md` v2, `ADR-004`, `ADR-005`

## 1. Review Findings and Human Decisions

| Finding | Identified by (AI/Human) | Decision (accept/reject/defer) | Justification |
| --- | :---: | :---: | --- |
| **F1 — GitHub Pages vs DEI VM deployment:** Deploying `metro-web` to GitHub Pages rebuilt the bundle (`T03` violation) and bypassed containerized Dev/Prod VM deployment (`CON-DEP-01..03`). | Professor + Human | **Accept** | Removed GitHub Pages; standardized on DEI Ubuntu VMs with Nginx runtime env injection and immutable GHCR images (`ADR-004`). |
| **F2 — CI vs CD vs CDE conflation:** Single workflow mixed integration checks with deployment; missing human approval gate before production (`CON-CI-03`). | Professor + Human | **Accept** | Split into `ci.yml` (CI), `cd-dev.yml` (automated CD to Dev), and `cd-prod.yml` (manual CDE with `production` environment approval gate). |
| **F3 — Pwn-request audit & CODEOWNERS coverage (`PL8`):** Audited `ci.yml`, `cd-dev.yml`, `cd-prod.yml` against PL8 (no `pull_request_target`, untrusted inputs quarantined in `env:`), and `CODEOWNERS` omitted DevOps team member `@pepeeemv` on `.github/workflows/`, `infra/`, and `.ai/sdd/`. | AI + Human | **Accept** | Confirmed workflows are safe from pwn requests and added `@pepeeemv` to owned DevOps/SDD paths in `.github/CODEOWNERS` (keeping `ci.yml` untouched on this branch due to PAT `workflow` scope). |

## 2. Feature-Level Traceability Matrix

| Project source or documented assumption | Requirement ID | Design element | Task ID | Acceptance criterion |
| --- | --- | --- | --- | --- |
| `SRC-14`, `ADR-004` | `CON-CI-01`, `CON-CI-02` | `.github/workflows/ci.yml`, `HealthController` (`APP_VERSION`) | `PLT-T01` | CI builds, tests, scans, and pushes SHA-tagged image once (`PLT-S1`) |
| `SRC-14`, `SRC-15` | `CON-CI-03`, `CON-CI-04` | `cd-dev.yml`, `cd-prod.yml` (`environment: production`, `PREVIOUS_TAG` rollback) | `PLT-T02`, `PLT-T07` | Prod gate pauses for approval; failed `/health` rolls back automatically (`PLT-S2`, `PLT-S3`) |
| `SRC-15` | `CON-DEP-01..05` | `Dockerfile`, `docker-compose.{dev,prod}.yml`, `infra/bootstrap-vm.sh`, `.gitleaks.toml` | `PLT-T01..04` | All components run in containers on separate DEI VMs with zero committed secrets |
| `SRC-17` | `NFR-OBS-01..03` | `HealthController`, `CorrelationId` middleware, Prometheus/Grafana | `PLT-T04`, `PLT-T06` | `/health` exposes version+deps; logs correlate across services; dashboard+alert active |

## 3. Testability Challenge (PL6 Part 5 Step 4)

Target requirement: **`CON-CI-04`** (deployment validation and automatic rollback) — 3 acceptance scenarios without inventing new business rules:

1. **Healthy release passes gate:** Deploying an image whose `/health` returns `200 Healthy` with `Version == IMAGE_TAG` succeeds and keeps the new container running.
2. **Unhealthy release triggers rollback:** Deploying an image that fails `/health` after 12×5s retries automatically redeploys `PREVIOUS_TAG` and exits non-zero.
3. **Version mismatch triggers rollback:** Deploying an image whose `/health` returns `200 Healthy` but reports a stale `Version != IMAGE_TAG` is rejected and rolled back.

## 4. Short AI-Use Record

- **Tool/model:** Antigravity agent following `PL6`/`PL8` guides and `ADR-004`/`ADR-005`.
- **Human review:** Verified workflow files (`ci.yml`, `cd-dev.yml`, `cd-prod.yml`), `CODEOWNERS` alignment, and DEI VM architecture (`bootstrap-vm.sh`).
