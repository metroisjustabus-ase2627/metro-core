# ADR-004 — DEI Virtual Machine Deployment (No GitHub Pages) and CI / CD / CDE Separation

- **Status:** Accepted
- **Date:** 2026-11-24
- **Traces to:** `CON-DEP-01`, `CON-DEP-02`, `CON-DEP-03`, `CON-DEP-04`, `CON-DEP-05`, `CON-CI-01`, `CON-CI-02`, `CON-CI-03`, `CON-CI-04`, `NFR-OBS-01`

## Context

Previously:
1. `metro-web` rebuilt the Angular bundle with `--base-href "/metro-web/"` and deployed statically to GitHub Pages, violating **Build Only Once**, container-only deployment (`CON-DEP-01`), and VM-hosted dev/prod separation (`CON-DEP-02`, `CON-DEP-03`).
2. Both repositories placed CI and deployment jobs inside a single workflow named `CI`, blurring the distinction between Continuous Integration (CI), Continuous Delivery (CDE), and Continuous Deployment (CD).

## Decision

1. **Remove GitHub Pages completely:** All application components (`metro-web`, `metro-core`, `metro-notifications`, `PostgreSQL`, `RabbitMQ`) deploy exclusively as Docker containers on two **DEI Virtual Machines** (`Development` and `Production`, requested via `my.dei.uc.pt`), provisioned reproducibly via `metro-core/infra/bootstrap-vm.sh` and Docker Compose files.
2. **Enforce Build Only Once:**
   - CI builds each container image **once** and publishes `ghcr.io/metroisjustabus-ase2627/<service>:<commit-sha>` with `APP_VERSION=<commit-sha>` exposed on `GET /health`.
   - `metro-web` configures its upstream API at container startup via Nginx `envsubst` (`API_UPSTREAM`), allowing the exact same immutable image to run locally, on Dev VM, and on Prod VM without recompilation.
3. **Separate CI, CD (Development), and CDE (Production) into distinct workflows:**
   - **CI (`.github/workflows/ci.yml`):** Automated build, unit tests + coverage, formatting, static analysis, SCA vulnerability check (blocking), Gitleaks secret scan (`CON-DEP-05`), and packaging of the immutable GHCR image.
   - **CD — Development VM (`.github/workflows/cd-dev.yml`):** Automatically deploys the exact `<commit-sha>` image to the DEI Dev VM after green CI on `main` (via self-hosted runner `CON-DEP-03` or SSH fallback), validates `/health` (`Healthy` + exact SHA), and automatically rolls back on failure.
   - **CDE — Production VM (`.github/workflows/cd-prod.yml`):** Controlled promotion (`workflow_dispatch` + GitHub `production` environment **manual approval gate** — human-in-the-loop Continuous Delivery) deploying the exact Dev-verified `<commit-sha>` image to the DEI Production VM, followed by `/health` + SHA verification and automatic rollback (`CON-CI-04`).
4. **Production Deployment Strategy (`CON-DEP-04`):**
   - **Selected strategy:** **Blue-Green deployment via Nginx reverse-proxy upstream switch** on the DEI Production VM. Two container slots (`blue` on localhost port `8081`, `green` on localhost port `8082`) run behind the Production Nginx TLS proxy (`NFR-SEC-03`). A new release starts in the inactive slot, passes `/health` (`Healthy` + exact `APP_VERSION == IMAGE_TAG`) and smoke checks before Nginx atomically reloads the active upstream. The previous slot remains warm for near-instant rollback (`CON-CI-04`).
   - **Explicitly rejected for Production:** Big Bang / in-place container recreate (incurs downtime and full blast radius, and `CON-DEP-04` requires one of rolling, blue-green, canary, shadow, or A/B). Dev VM may use fast compose recreate for low-overhead iteration; Production transitions to Blue-Green slots when the DEI Prod VM and Nginx reverse proxy are provisioned (`PLT-T04`).

## Alternatives Considered

| Option | Build Only Once | Meets `CON-DEP-01..04` | Separation of CI / CDE / CD | Verdict |
| --- | --- | --- | --- | --- |
| GitHub Pages for `metro-web` | Violated (rebuilds bundle) | Violated (no container/VM/health SHA) | Blurred | Rejected |
| Big Bang / in-place Docker Compose recreate in Production | Yes | Violated (`CON-DEP-04` requires rolling/blue-green/canary/shadow/A-B) | Yes | Rejected for Prod (Dev only) |
| Full auto-CD straight to Production without approval | Yes | Yes | High risk before full E2E/load suite matures | Deferred (use CDE now) |
| **DEI VMs (Dev + Prod) + Self-Hosted Runner + Separated CI / CD-Dev / CDE-Prod + Blue-Green Prod Switch** | **Strict** | **Full (`CON-DEP-01..05`)** | **Explicit and auditable** | **Selected** |

## Consequences

- GitHub Actions self-hosted runners on DEI VMs connect outbound over HTTPS (443), enabling automated VM deployments behind the DEI firewall without exposing public SSH.
- Production promotion requires configuring `production` environment required reviewers in GitHub repository settings.
