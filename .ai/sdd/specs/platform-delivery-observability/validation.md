# Validation — `platform-delivery-observability` (`metro-core`, PL7 Working Baseline)

- **Feature folder:** `.ai/sdd/specs/platform-delivery-observability/`
- **Status:** Base CI/CD workflows & compose artifacts in repository (`PLT-T01..T03`); DEI VM provisioning, system test job, observability stack, and live rollback verification (`PLT-T04..T07`) pending.

## Scope and Traceability

| Requirement / Scenario | Task | Code Location | Test Identifier | Final Result |
| --- | --- | --- | --- | :---: |
| `CON-CI-01`, `CON-CI-02` (`PLT-S1`) | `PLT-T01` | `.github/workflows/ci.yml`, `HealthController.cs` | GitHub Actions `CI` workflow (`Build and Unit Tests`, `Static Analysis and Security Checks`, `Package Immutable Docker Image`) | **Implemented (CI runs on GitHub)** |
| `CON-CI-03`, `CON-CI-04` (`PLT-S2`, `PLT-S3`) | `PLT-T02`, `PLT-T07` | `.github/workflows/cd-dev.yml`, `.github/workflows/cd-prod.yml` | Live VM broken-release rollback demo (`PLT-T07`) | **Pending DEI VMs (`PLT-T04`)** |
| `CON-DEP-02`, `CON-DEP-03` | `PLT-T02`, `PLT-T04` | `infra/bootstrap-vm.sh`, `docker-compose.{dev,prod}.yml` | VM provisioning & self-hosted runner registration | **Pending DEI VMs (`PLT-T04`)** |
| `PL8` workflow security & ownership | `PLT-T03` | `.github/CODEOWNERS`, `.github/workflows/*.yml` | Static inspection (no `pull_request_target`, no untrusted PR input interpolation, CODEOWNERS paths) | **Verified by inspection** |
| `NFR-OBS-02..03`, `NFR-PERF-01` | `PLT-T06` | Pending (`Metro.Api` correlation middleware, observability compose, `k6`) | Correlation trace + dashboard alert + `k6` report | **Not run (pending implementation)** |

## Execution Evidence

Working directory: `metro-core` repository root.

- **Prior recorded evidence (commit `6f18240` / `accounts-access/validation.md`):**
  - `docker compose -f docker-compose.yml config -q` → exit `0`
  - `docker compose -f docker-compose.dev.yml config -q` → exit `0`
  - `docker compose -f docker-compose.prod.yml config -q` → exit `0`
- **Current session inspection:**
  - Verified `.github/workflows/ci.yml`, `cd-dev.yml`, `cd-prod.yml`, `infra/bootstrap-vm.sh`, and `.github/CODEOWNERS` against `PL8` and `ADR-004`.
  - Live DEI VM deployment and `PLT-T04..T07` have **not** been executed yet.

## AI Assistance and Human Decisions

- **Tool/model:** Antigravity agent (PL6/PL7 artifact consolidation + PL8 workflow hardening).
- **Human decision:** Kept pending VM/observability tasks explicitly marked `Pending` / `Not run` rather than claiming completion prior to provisioning the DEI VMs.

## Limitations and Reflection

- Requires requesting and bootstrapping the two DEI Ubuntu VMs (`my.dei.uc.pt`) and configuring GitHub `production` environment required reviewers to complete `PLT-T04` and `PLT-T07`.
