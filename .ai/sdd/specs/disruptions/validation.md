# Validation — `disruptions`

- **Feature folder:** `.ai/sdd/specs/disruptions/`
- **Status:** Domain entities, `DisruptionOverlayService`, EF Core/Dapper repositories, atomic `OutboxMessage` writes, `Q-03`/`Q-04` policies, API controller, unit tests, PostgreSQL integration tests, event schema contract tests, and Dev VM E2E system test passing (CI Run #46 + 2026-12-08 Dev VM run).

## Scope and traceability

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `FR-DIS-01..03`, `FR-NET-04` (`DIS-S1..S4`) | `DIS-T01..05` | `Disruption.cs`, `DisruptionOverlayService.cs`, `DisruptionHandlers.cs`, `DisruptionQueryRepository.cs` | `DisruptionOverlayServiceTests`, `DisruptionHandlersTests` | **Pass** (unit) |
| `FR-OPS-04`, `FR-SUB-04`, `NFR-SEC-02` (`DIS-S5..S6`) | `DIS-T06..07` | `DisruptionsController.cs`, `NetworkCommandHandlers.cs` | `UpdateDisruptionHandler_AppliesQ03FiveMinuteThresholdForNotifications`, `TransitFlowIntegrationTests`, `NetworkIntegrationTests`, `StaffEndpointAuthorizationMatrixTests`, `InterfaceContractTests`, `tests/system/e2e_disruption_notification.sh` | **Pass** (CI Run #46 + Dev VM E2E) |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (.NET 10 SDK).

- Build: `dotnet build Metro.sln -c Release` -> `0 Warning(s), 0 Error(s)`.
- Unit tests: `Metro.Domain.Tests` (42/42 passed), `Metro.Application.Tests` (65/65 passed).
- Integration & Contract CI (2026-12-09, CI Run #46, `https://github.com/metroisjustabus-ase2627/metro-core/actions/runs/48263883839`): `Metro.Integration.Tests` (71/71 passed against `postgres:16-alpine`, **182 / 182 total passed**). **PL7 Red-to-Green note:** CI Run #45 failed on `Diversion` test payload (`delayMinutes` must be null for non-`Delay` disruptions per `CreateDisruptionCommandValidator`), fixed in commit `c3a219b` (Run #46 green). Covers delay & skip-stop diversions, closing disruptions (`POST /close` removing from `/active` while retaining history), Staff `401`/`403` RBAC, and `disruption.changed.v1` JSON Schema validation on real persisted `OutboxMessage` payloads.
- Live Dev VM System E2E (2026-12-08, `docs/evidence/system-test-dev-2026-12-08.md`): `tests/system/e2e_disruption_notification.sh --fault` passed (`15 passed, 0 failed`).

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity agent implemented `Disruption` aggregate, `DisruptionOverlayService`, atomic outbox persistence, and unit tests.
- Human review and significant decision(s): Added Windows/Linux fallback timezone resolution (`Europe/Lisbon` / `GMT Standard Time`) and detached-state guard in `DisruptionRepository.UpdateAsync`.

## Limitations and reflection

- Backend disruption flows, Outbox event schema conformance, and Dev VM RabbitMQ delivery are verified (`CI Run #46` + `system-test-dev-2026-12-08.md`).
