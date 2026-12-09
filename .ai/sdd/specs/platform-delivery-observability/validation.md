# Validation — `platform-delivery-observability`

- **Feature folder:** `.ai/sdd/specs/platform-delivery-observability/`
- **Status:** Base CI/CD workflows, security hardening, and SDD governance artifacts implemented in repo (`PLT-T01..T03`); DEI VM provisioning, Blue-Green Nginx proxy, system test job, observability stack, `k6` load test, and `NFR-REL-01` client policy (`PLT-T04..T08`) **not yet executed**.

## Scope and traceability

Selected complete scenario(s): `PLT-S1` and `PLT-S5` (repository/CI baseline); `PLT-S2`, `PLT-S3`, `PLT-S4` pending DEI VMs and integration suite.

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `CON-CI-01`, `CON-CI-02`, `CON-DEP-05`, `NFR-OBS-01` (`PLT-S1`) | `PLT-T01` | `.github/workflows/ci.yml`, `.gitleaks.toml`, `HealthController.cs` | GitHub Actions `CI` workflow (`build`, `quality`, `artifact`) + local `dotnet build` (`0` warnings/errors) | **Pass** (CI unit/build/SCA/Gitleaks; `integration-system` job pending `PLT-T05`) |
| `CON-PRC-01..04` (`PLT-S5`) | `PLT-T03` | `.github/CODEOWNERS`, `.github/workflows/*.yml`, `.ai/sdd/specs/`, `docs/traceability.json` | Automated traceability & SDD structure validation script + static workflow security audit | **Pass** (inspection & script verified 2026-11-29) |
| `CON-CI-03`, `CON-CI-04`, `CON-DEP-02..04` (`PLT-S2`, `PLT-S3`) | `PLT-T02`, `PLT-T04`, `PLT-T07` | `.github/workflows/cd-{dev,prod}.yml`, `infra/bootstrap-vm.sh`, `infra/deploy-bluegreen.sh`, `infra/nginx/api.conf.template`, `docker-compose.{dev,prod}.yml` | Live: CD-Dev run #6 (2026-12-04), CDE-Prod run 47381317082 approved by ImaJellyfis. Offline: `tests/infra/bluegreen_test.sh` (T1–T6) | **Pass** (VMs, runner, Dev deploy, Prod approval gate, offline Blue-Green logic 21/21); **Not run**: first live Blue-Green release + broken-release demo (`PLT-T07`). `NFR-SEC-03` deferred (§7). |
| `CON-TST-01` (`PLT-S5`) | `PLT-T05` | Pending (`tests/Metro.Integration.Tests/`, CI compose job) | Integration, contract, and fault-isolation suites in pipeline | **Not run** |
| `NFR-OBS-02`, `NFR-OBS-03` (`PLT-S3`) | `PLT-T06` | `src/Presentation/Metro.Api/Middleware/CorrelationIdMiddleware.cs`, `Program.cs` (`AddJsonConsole`, `UseHttpMetrics`, `MapMetrics`), `infra/observability/` | `PlatformObservabilityTests` (`Request_WithoutCorrelationId_ResponseCarriesNewCorrelationId`, `Request_WithCorrelationId_ResponseEchoesSameCorrelationId`, `Metrics_WithoutAuthentication_ExposesHttpRequestMetrics`); `promtool test rules alerts_test.yml` | **Pass** (API side + alert rules, local); **Not run:** AMQP propagation and queue depth (`subscriptions-notifications`), live stack on the Prod VM |
| `NFR-PERF-01` | `PLT-T06` | — | `k6` 50-VU report | **Out of scope** (`docs/final-delivery-plan.md` §7) |
| `NFR-REL-01` (`PLT-S4`) | `PLT-T08` | Pending (resilience policy + delayed-dependency test) | `PLT_S4_DelayedDependency_FailsFastWithin20s` (planned) | **Not run** |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (`Metro.sln`, .NET 10 SDK `10.0.300`, Node.js).

- Initial command (2026-11-29 workflow security & SDD audit): Static inspection of `.github/workflows/{ci,cd-dev,cd-prod}.yml`, `.github/CODEOWNERS`, `.ai/sdd/specs/*`, and `docs/traceability.json`.
  Result: Identified `cd-dev.yml` `workflow_run` missing `event == 'push'` / `head_repository` guard, unvalidated `IMAGE_TAG` in `cd-dev.yml`/`cd-prod.yml`, direct `${{ steps.meta.outputs.tags }}` interpolation in `ci.yml`, incomplete `CODEOWNERS` paths, Big Bang recreate in `PLT-D1` (`CON-DEP-04` violation), and missing requirements (`CON-TST-01`, `CON-PRC-01`, `CON-PRC-03`, `NFR-REL-01`) in traceability/specs.
- Final command(s):
  - `dotnet build Metro.sln -c Release --no-restore -m:1 /nr:false /p:UseSharedCompilation=false` → `Build succeeded. 0 Warning(s), 0 Error(s)` (exit `0`).
  - Prior compose validation (commit `6f18240`): `docker compose -f docker-compose.{yml,dev.yml,prod.yml} config -q` → exit `0`.
  - Automated traceability/JSON/path validation script (`2026-11-29`) → verifies valid JSON, 71/71 requirement IDs covered in `docs/traceability.json` and `.ai/sdd/specs/`, 9/9 feature folders containing complete SDD artifacts (`.status`, requirements, design, tasks, review, validation), and 100% existing code/test paths.
  Result: Repo-level build, traceability, and workflow security hardening verified; DEI VM deployment, Blue-Green switch, `k6`, observability, and `NFR-REL-01` tests remain **Not run**.

- 2026-12-04 live (DEI VMs): `curl -s http://localhost:8080/health` on metro-dev → `{"status":"Healthy","version":"df0c5d4d441153d38489418fefcf1b8665b40405","environment":"Development",...,"postgresql":"Healthy"}`; same from the team PC over the DEI VPN. CD-Dev run #5 failed (Docker Hub `i/o timeout` while pulling `postgres:16-alpine`), run #6 green. CDE-Prod run 47381317082: waited for review, approved by ImaJellyfis, deploy job 31 s, Success.
- 2026-12-07 offline (`PLT-T04`): `bash tests/infra/bluegreen_test.sh` → `Result: 21 passed, 0 failed` (T1 first release → blue; T2 second release → green, blue kept warm; T3 unhealthy release → proxy stays on blue, green stopped, exit non-zero; T4 wrong SHA → no switch; T5 `--rollback` → back to blue; T6 non-SHA tag refused before any docker call). Mutation check: with the slot health gate disabled the suite reports `1 failed`. `bash -n infra/deploy-bluegreen.sh` → OK; `docker compose -f docker-compose.prod.yml --env-file <test env> config` → OK (slots on 127.0.0.1:8081/8082, proxy on 8080).

- 2026-12-07 (`PLT-T06`, monitoring stack): `infra/observability/` (Prometheus `v3.4.0`, Grafana `11.6.0`, alert rules `MetroApiDown`, `MetroApiHighErrorRate`, dashboard with request rate, error rate, p95 latency, slots up). Checks run: YAML/JSON parse OK; `docker compose -f infra/observability/docker-compose.yml config -q` → OK. `docker run --rm -v "${PWD}:/o" -w /o --entrypoint promtool prom/prometheus:v3.4.0 test rules alerts_test.yml` (team PC, 2026-12-07 12:50) → `SUCCESS` (4 test groups: all slots down → `MetroApiDown` fires; one slot up during a switch → no alert; 9% 5xx → `MetroApiHighErrorRate` fires; 1% 5xx → no alert). **Not run yet:** live stack on the Prod VM. App side (correlation ID, `/metrics`) is prompt `.ai/prompts/04-plt-t06-observability.md`, run in Claude Code (VS Code).

- 2026-12-07 (`PLT-T06`, API side, Claude Code in VS Code, team PC; .NET SDK `10.0.404`, Docker `29.8.2`):
  - **Red** (tests added, no production code yet): `dotnet test tests/Metro.Integration.Tests/Metro.Integration.Tests.csproj --filter "FullyQualifiedName~PlatformObservabilityTests"` → `Failed! - Failed: 3, Passed: 0, Skipped: 0, Total: 3`. Both correlation tests: `response.Headers.TryGetValues(CorrelationHeader, out var values) should be True but was False`; metrics test: `response.StatusCode should be HttpStatusCode.OK but was HttpStatusCode.NotFound`.
  - **Green** (after `CorrelationIdMiddleware`, `AddJsonConsole(IncludeScopes = true)`, `prometheus-net.AspNetCore` 8.2.1 `UseHttpMetrics` + `MapMetrics("/metrics")`): same command → `Passed! - Failed: 0, Passed: 3, Skipped: 0, Total: 3`.
  - All test projects: `dotnet test Metro.sln` → Domain `22/22`, Application `47/47`, Integration `18/18` passed (exit `0`).
  - `dotnet build Metro.sln -c Release -m:1 /nr:false /p:UseSharedCompilation=false --no-incremental` → `2 Warning(s), 0 Error(s)`. Both warnings are in `Metro.Integration.Tests` and also appear on a clean worktree of `HEAD` `499b5c2` (before this change): `CS0618` `MetroApiFactory.cs(13,54)` and `MSB3277` (`Microsoft.EntityFrameworkCore.Relational` 10.0.4 vs 10.0.12). This change adds no warnings; see `review.md` F12.
  - `dotnet format whitespace Metro.sln --verify-no-changes` → exit `0`.
  - `dotnet list Metro.sln package --vulnerable --include-transitive` → all 12 projects `has no vulnerable packages given the current sources` (exit `0`).
  - Manual smoke (local `postgres:16-alpine`, `dotnet run -c Release`, `Logging:LogLevel:Microsoft.AspNetCore=Information`): `GET /api/v1/users` with `X-Correlation-Id: smoke-corr-42` → `401`, response header `X-Correlation-Id: smoke-corr-42`; JSON log lines of `JwtBearerHandler` and `DefaultAuthorizationService` carry scope `{"CorrelationId":"smoke-corr-42"}`. `GET /metrics` → `200` with `http_requests_received_total{code="401",method="GET",controller="User",action="List",endpoint="api/v1/users"} 1`. Host lines `Request starting` / `Request finished` (`Microsoft.AspNetCore.Hosting.Diagnostics`) have no `CorrelationId` (F11).
  - **Not covered by an automated test:** `CorrelationId` in log scopes (manual smoke only) and the header on a 500 response (no endpoint throws on demand).

- 2026-12-08/09 **live on the Prod VM** (Filippo): CDE-Prod run 48124572270 (SHA `48e339d`, approved by a second member) → `[notifications] release ... live`, `[blue-green] ... goes to slot: blue`, old `metro-prod-api` removed once, `proxy now points to slot 'blue'`, public `/health` Healthy with the SHA (`PLT-S2` happy path, first live Blue-Green release). 9 Dec 12:52: monitoring stack started (runbook §6b); first start showed Grafana `permission denied` on provisioning (files copied from Windows) → fixed with `chmod -R a+rX`, step added to the runbook. Prometheus targets: blue UP, green DOWN (never deployed). Grafana dashboard with request rate, p95 latency and slots up after ~2 req/s of traffic. **Alert test (`NFR-OBS-03`):** `docker stop metro-prod-api-blue` → `MetroApiDown` PENDING after ~9 s, FIRING after 1 min 12 s; `docker start` restored it. Screenshots: `docs/evidence/monitoring-prod-2026-12-09/`. Dashboard error-rate panel changed to show 0 % instead of "No data" when there are no 5xx (`or vector(0)`).

- 2026-12-09 13:15 **live broken-release demo on Prod (`PLT-T07`, `PLT-S2`)**: before: `/health` = `48e339d`, `active_slot` = blue. Port 127.0.0.1:8082 taken by a dummy container (`block-green`), then CDE-Prod run 48310189739 with `4fdc161`: notifications released to `4fdc161` (healthy), API → slot green → `Bind for 127.0.0.1:8082 failed: port is already allocated` → job failed (exit 1); the proxy was never switched and `/health` stayed on `48e339d`. Defect found: the rollback steps did not run on this path (review F13). Red: `bluegreen_test.sh` `24 passed, 3 failed`, `notifications_deploy_test.sh` `20 passed, 2 failed`; Green after the fix: `27 passed, 0 failed` and `22 passed, 0 failed`.

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity (`Gemini 2.5 Pro`) audited all workflows, ADRs, and platform specs against SDD/TDD, ISO/IEC/IEEE 29148, Blue-Green deployment, and GitHub Actions security best practices.
- Human review and significant decision(s): Pending human team review of Blue-Green Prod VM setup (`PLT-T04`), pushing `.github/workflows/*.yml` with a `workflow`-scoped token, and configuring GitHub branch protection + `production` required reviewers.
- Artifact refinements, if any: Replaced Big Bang recreate with Blue-Green (`ADR-004`, `PLT-D1`), decomposed §2 into 20 singular rows, added `PLT-T08` (`NFR-REL-01`), and hardened all 3 workflow files + `CODEOWNERS`.

## Limitations and reflection

- Requesting and provisioning the two DEI Ubuntu VMs (`my.dei.uc.pt`) and configuring GitHub `production` environment reviewers remain prerequisites for `PLT-T04`, `PLT-T06`, and `PLT-T07`.
- Security auditing of `cd-dev.yml` and `cd-prod.yml` uncovered subtle `workflow_run` and input-validation flaws that an earlier superficial AI review had missed, reinforcing `CON-PRC-01` (*treat AI claims as unverified until independently audited*).
