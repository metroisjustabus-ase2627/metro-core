# Specification Review — `platform-delivery-observability` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/platform-delivery-observability/`
- **Reviewed artifacts:** `requirements.md`, `design.md`, `tasks.md`, `docs/spec/requirements.md` v2, `ADR-004`, `ADR-005`, `.github/workflows/*.yml`, `.github/CODEOWNERS`

## 1. Review Findings and Human Decisions

| Finding | Identified by (AI/Human) | Decision (accept/reject/defer) | Justification |
| --- | :---: | :---: | --- |
| **F1 — GitHub Pages vs DEI VM deployment:** Deploying `metro-web` to GitHub Pages rebuilt the bundle (violating Build Only Once) and bypassed containerized Dev/Prod VM deployment (`CON-DEP-01..03`). | Professor + Human | **Accept** | Removed GitHub Pages; standardized on DEI Ubuntu VMs with Nginx runtime env injection and immutable GHCR images (`ADR-004`). |
| **F2 — CI vs CD vs CDE conflation:** Single workflow mixed integration checks with deployment; missing human approval gate before Production (`CON-CI-03`). | Professor + Human | **Accept** | Split into `ci.yml` (CI), `cd-dev.yml` (automated CD to Dev), and `cd-prod.yml` (manual CDE with `production` environment approval gate). |
| **F3 — Security gaps in GitHub Actions workflows & `CODEOWNERS`:** Previous `review.md` claimed workflows had zero security issues, yet `cd-dev.yml` used `workflow_run` without verifying `event == 'push'` and `head_repository.full_name == github.repository` (fork PR from a branch named `main` could trigger Dev runner), `cd-dev.yml`/`cd-prod.yml` passed unvalidated `inputs.image_tag` into `ref:` and shell, `ci.yml` interpolated `${{ steps.meta.outputs.tags }}` directly in `run:`, and `CODEOWNERS` omitted `@pepeeemv` on `.ai/steering/`, `.ai/prompts/`, `.cursor/`, `.claude/`. | AI (Gemini 2.5 Pro) | **Accept (applied locally — note PAT `workflow` scope on push)** | Hardened `cd-dev.yml`, `cd-prod.yml`, `ci.yml`, and `.github/CODEOWNERS` directly on this branch (`PLT-T03`). Pushing `.github/workflows/*.yml` requires a GitHub token with `workflow` scope (or SSH/GitHub CLI). |
| **F4 — `PLT-D1` Big Bang / Compose recreate violated `CON-DEP-04`:** Previous `PLT-D1` proposed *"Compose recreate-with-health-rollback"*, which is Big Bang/recreate (incurs downtime and is excluded from `CON-DEP-04` allowed strategies: rolling, blue-green, canary, shadow, A/B). | AI (Gemini 2.5 Pro) | **Accept (pending team confirmation of Prod VM slots)** | Standardized `PLT-D1` and `ADR-004` on **Blue-Green deployment via Nginx upstream switching** (`blue:8081` / `green:8082`) for Production, limiting compose recreate to Dev iteration (`PLT-T04`). |
| **F5 — ISO 29148 C5 compound rows & dropped requirements (`CON-TST-01`, `CON-PRC-01..04`, `NFR-REL-01`):** Previous `requirements.md` merged 18+ requirements into 6 compound rows, dropped `CON-TST-01` and `CON-PRC-01..04` from §2/matrix, and omitted any design, scenario, or task for `NFR-REL-01`. | AI (Gemini 2.5 Pro) | **Accept** | Decomposed §2 into 20 singular EARS rows (1 requirement ID per row), added `PLT-S4` & `PLT-T08` for `NFR-REL-01`, added `PLT-S5` for `CON-TST-01` / `CON-PRC-01..04`, and updated §2 Traceability Matrix to 100% coverage. |
| **F6 — Deployment tooling revision (`PLT-T04`, 2026-12-07):** `cd-prod.yml` checked out the compose file at the image SHA. Images built before Blue-Green have no slot compose or deploy script, so they could not be promoted or restored with the new strategy. | AI (Claude Opus 5.5) | **Accept** | `cd-prod.yml` now takes compose, Nginx template and `deploy-bluegreen.sh` from the workflow revision (`main`, the only branch allowed by the `production` environment); the application still comes only from the immutable image `IMAGE_TAG`. |
| **F7 — HTTPS on the Prod proxy (`NFR-SEC-03`):** design asked for Nginx TLS. | Human (team, 2026-12-03) | **Defer** | Out of scope for the final delivery (`docs/final-delivery-plan.md` §7): the Blue-Green proxy serves HTTP inside the DEI network. |
| **F8 — Shared database across slots:** blue and green use the same PostgreSQL database. | AI (Claude Opus 5.5) | **Accept (constraint documented)** | Releases must keep schema changes backward compatible with the previous release (expand first, remove later); stated in `infra/deploy-bluegreen.sh`. `postgres` is started with `--no-recreate` so a release never restarts the database. |

## 2. Feature-Level Traceability Matrix

| Project source or documented assumption | Requirement ID | Design element | Task ID | Acceptance criterion |
| --- | --- | --- | --- | --- |
| `SRC-14`, `ADR-004` | `CON-CI-01` | `.github/workflows/ci.yml`, `cd-dev.yml`, `cd-prod.yml` | `PLT-T01`, `PLT-T02`, `PLT-T05` | Build, tests, format, analyzers, SCA, Gitleaks, integration/system jobs automated (`PLT-S1`) |
| `SRC-14`, `ADR-004` | `CON-CI-02` | `ci.yml` (`APP_VERSION=${{ github.sha }}`), `Dockerfile`, `HealthController` | `PLT-T01` | Commit SHA -> GHCR tag -> `GET /health` `version` matches (`PLT-S1`) |
| `SRC-14`, `ADR-004` | `CON-CI-03` | `ci.yml` gates + `cd-prod.yml` `environment: production` approval | `PLT-T02`, `PLT-T04` | Failing CI blocks promotion; Prod pauses for human approval (`PLT-S3`) |
| `SRC-14`, `SRC-15`, `ADR-004` | `CON-CI-04` | `cd-dev.yml` & `cd-prod.yml` `/health` + SHA verification + auto-rollback | `PLT-T02`, `PLT-T04`, `PLT-T07` | Broken release triggers automatic rollback / aborts Blue-Green switch (`PLT-S2`) |
| `SRC-15` | `CON-DEP-01` | `Dockerfile`, `docker-compose.{yml,dev.yml,prod.yml}` | `PLT-T02` | All app components & supporting services run in containers |
| `SRC-15`, `ADR-004` | `CON-DEP-02` | `infra/bootstrap-vm.sh`, `docker-compose.{dev,prod}.yml` | `PLT-T02`, `PLT-T04` | Separate Dev and Prod DEI VMs reproducible from Git (`PLT-S3`) |
| `SRC-15`, `PLT-D2` | `CON-DEP-03` | Dev DEI VM systemd self-hosted runner (`DEV_RUNNER`) | `PLT-T04`, `PLT-T05` | Pipeline logs show self-hosted runner executing tests and Dev deploys (`PLT-S3`) |
| `SRC-15`, `PLT-D1`, `ADR-004` | `CON-DEP-04` | Blue-Green Nginx upstream slots (`blue:8081` / `green:8082`) in Prod (`ADR-004`) | `PLT-T04`, `PLT-T07` | Zero-downtime Blue-Green promotion demonstrated (`PLT-S2`) |
| `SRC-15` | `CON-DEP-05` | `.gitleaks.toml`, CI Gitleaks scan, `${VAR:?}` env files outside Git | `PLT-T01`, `PLT-T02`, `PLT-T04` | Zero secrets committed; Gitleaks passes (`PLT-S1`) |
| `SRC-13` | `CON-TST-01` | xUnit unit/integration/system/contract + analyzers + `k6` + SCA/Gitleaks | `PLT-T01`, `PLT-T05`, `PLT-T06`, `PLT-T08` | Full automated test pyramid reported in CI (`PLT-S5`) |
| `SRC-16`, `PLT-D3` | `CON-PRC-01` | `.github/CODEOWNERS`, `.status` gates, specification review & validation records | `PLT-T03` | AI outputs reviewed & verified before merge (`PLT-S5`) |
| `SRC-16`, `FB-M1` | `CON-PRC-02` | `.ai/logs/sessions/<member>/*.jsonl`, `report.mjs`, `summary.md` | `PLT-T03` | Significant AI interactions logged by all 5 team members (`PLT-S5`) |
| `SRC-14`, `SRC-16` | `CON-PRC-03` | Per-feature `review.md` matrices + 71-item `docs/traceability.json` | `PLT-T03` | 71/71 requirements traced source -> code/test (`PLT-S5`) |
| `FB-M1`, `ADR-005` | `CON-PRC-04` | `.ai/steering/*` + 9 `.ai/sdd/specs/<feature>/{.status,requirements,design,tasks,review,validation}.md` | `PLT-T03` | Complete SDD workflow maintained in repo (`PLT-S5`) |
| `SRC-15`, `SRC-17` | `NFR-OBS-01` | `HealthController` (`GET /health` checking PostgreSQL + RabbitMQ + `APP_VERSION`) | `PLT-T01`, `PLT-T05` | `/health` reports dependency statuses & exact SHA (`PLT-S2`) |
| `SRC-17` | `NFR-OBS-02` | `CorrelationIdMiddleware` (`X-Correlation-Id` across HTTP + AMQP logs) | `PLT-T06` | Single action traced across service logs via correlation ID |
| `SRC-17` | `NFR-OBS-03` | Prometheus + Grafana + exporters + alert rule (`infra/observability/`) | `PLT-T06` | Dashboard displays rate/errors/latency/queue + tested alert (`PLT-S3`) |
| `SRC-12`, `D-08` | `NFR-REL-01` | Outbound HTTP Polly/Resilience (`<= 5 s` timeout, `<= 3` retries) + Nginx timeouts | `PLT-T08` | Delayed dependency ends with defined error in `<= 20 s` (`PLT-S4`) |
| `D-08` | `NFR-PERF-01` | Dapper read path + `k6` 50-VU consultation load suite | `PLT-T06` | Consultation p95 latency `<= 500 ms` at 50 concurrent users |
| `SRC-15` | `NFR-SEC-03` | Nginx TLS termination on DEI Production VM | `PLT-T04` | Production browser traffic served exclusively over HTTPS (`PLT-S3`) |

## 3. Testability Challenge

Target requirement: **`CON-CI-04`** (deployment validation and automatic rollback) — 3 acceptance scenarios without inventing new business rules:

1. **Healthy release switches traffic cleanly:** Starting an image in the inactive Blue-Green slot whose `/health` returns `200 Healthy` with `version == IMAGE_TAG` switches Nginx upstream to the new slot and succeeds.
2. **Unhealthy release aborts switch and rolls back:** Starting an image that fails `/health` after retries keeps the previous healthy slot serving traffic, stops the broken container, and exits non-zero.
3. **Version mismatch aborts switch and rolls back:** Starting an image whose `/health` returns `200 Healthy` with a stale `version != IMAGE_TAG` is rejected and never promoted to live traffic.

## 4. Short AI-Use Record

- **Tool/model:** Antigravity (`Gemini 2.5 Pro`).
- **Representative instruction:** *"Audit `.ai/sdd/specs/platform-delivery-observability/`, `ADR-004`, `.github/workflows/*.yml`, and `.github/CODEOWNERS` against SDD/TDD, ISO/IEC/IEEE 29148, zero-downtime deployment, and GitHub Actions security standards; decompose all compound requirements into 20 singular rows, replace Big Bang recreate with Blue-Green (`CON-DEP-04`), add `NFR-REL-01` design/scenario/task, and fix workflow security vulnerabilities."*
- **Review findings & human decision status:** Caught and fixed 3 workflow security issues (`F3`), deployment strategy mismatch (`F4`), and ISO 29148 compound/omitted rows (`F5`); pending final team sign-off and DEI VM provisioning (`PLT-T04..T08`). **Team sign-off 2026-12-03:** all decisions in `requirements.md` §4 accepted as proposed (`.ai/sdd/decision-log.md`).

- **2026-12-07 (`PLT-T04`):** Claude (Opus 5.5, claude.ai linked to the team PC) wrote the Blue-Green compose, Nginx template, `deploy-bluegreen.sh`, the `cd-prod.yml` template and the offline test `tests/infra/bluegreen_test.sh`, following the approved design (`ADR-004`, `PLT-S2`). A mutation check (health gate disabled) made the test fail, so the test detects the main defect. Human review: Filippo (accept/modify recorded with `review.mjs`). Live run on the Prod VM pending (`PLT-T07`).
