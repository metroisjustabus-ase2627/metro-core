# Prompt 04 — PLT-T06 observability in Metro.Api (correlation ID + /metrics)

- **Version:** 1.0 (2026-12-07)
- **Phase:** `[test]` / `[code]` (instance of template `02-sdd-review-and-tdd.md`)
- **Run with:** Claude Code in VS Code, repository `metro-core`, so the session is logged in `.ai/logs/` (`CON-PRC-02`).
- **Already done outside this prompt:** Prometheus, alert rules + promtool tests, Grafana dashboard in `infra/observability/`; Nginx hides `/metrics` from the public proxy.

```text
[test][code] PLT-T06 observability in Metro.Api: X-Correlation-Id + Prometheus /metrics (NFR-OBS-02, NFR-OBS-03)

[ROLE / CONTEXT]
Act as a senior .NET engineer on MetroIsJustABus.
Read first: .ai/steering/*, .ai/sdd/specs/platform-delivery-observability/{requirements,design,tasks,validation}.md,
infra/observability/{prometheus.yml,alerts.yml,grafana/dashboards/metro-api.json},
src/Presentation/Metro.Api/Program.cs, tests/Metro.Integration.Tests/Infrastructure/*.
Do not touch .github/workflows, .ai/logs or any secret.

[TASK DEFINITION]
Follow the approved design (design.md §1 "Observability & Resilience"). Scope = only these two items.

1. Tests first (Red). In tests/Metro.Integration.Tests add PlatformObservabilityTests with [Trait("Requirement", ...)]:
   a. NFR-OBS-02: a request WITHOUT X-Correlation-Id gets a response header X-Correlation-Id with a new non-empty id.
   b. NFR-OBS-02: a request WITH X-Correlation-Id: test-corr-123 gets the same value back in the response header.
   c. NFR-OBS-03: GET /metrics returns 200, without authentication, and the body contains
      http_requests_received_total and http_request_duration_seconds (names used by alerts.yml and the dashboard).
   Run them and record the failing command + output (Red baseline).

2. Code (Green), smallest change:
   a. CorrelationIdMiddleware in Metro.Api: read X-Correlation-Id or create a new id (Guid "N"); keep it in HttpContext.Items;
      add it to the response header; open ILogger.BeginScope with CorrelationId for the whole request.
      Register it early in the pipeline (before routing, after UseExceptionHandler).
   b. Structured JSON console logs with scopes (builder.Logging.AddJsonConsole(o => o.IncludeScopes = true)),
      so every log line of a request carries CorrelationId.
   c. Prometheus metrics with the package prometheus-net.AspNetCore (latest stable that supports net10.0):
      app.UseHttpMetrics() and app.MapMetrics("/metrics"), reachable without auth and outside the rate limiter.
   Do not change /health, auth, or other behaviour.

3. Checks: dotnet build (0 warnings, 0 errors), dotnet format whitespace --verify-no-changes, all test projects green,
   NuGet SCA clean (dotnet list package --vulnerable --include-transitive).

4. Update the spec files (do not invent results):
   - tasks.md: PLT-T06 status = what is really done (k6 / NFR-PERF-01 is out of scope, docs/final-delivery-plan.md §7;
     queue length waits for RabbitMQ in subscriptions-notifications).
   - validation.md: exact Red and Green commands with their real output.
   - review.md: new findings, if any, with Identified by = AI (model) or Human.

[CONSTRAINTS]
- AI output is unverified until executed and reviewed by a human (CON-PRC-01). Never fabricate command output.
- Do not weaken tests to make them pass. Stop and ask if the design and the code disagree.

[SUCCESS CRITERIA]
New tests fail before the change and pass after it; build/format/SCA clean; spec files updated with real evidence.
Then remind the user to run:
node .ai/logs/tools/review.mjs <accepted|modified|rejected> "PLT-T06 correlation id + metrics" NFR-OBS-02 --minutes <N> --defects <N>
```
